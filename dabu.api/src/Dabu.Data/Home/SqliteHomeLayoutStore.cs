using System.Text.Json;
using Dabu.Core.Home;
using Dapper;

namespace Dabu.Data.Home;

internal sealed class SqliteHomeLayoutStore(SqliteDatabase database, SqliteWriter writer) : IHomeLayoutStore
{
    public async Task<IReadOnlyList<HomeCard>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var cards = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "select cards from home_layout where user_id = @userId",
            new { userId },
            cancellationToken: cancellationToken));
        return cards is null
            ? Enum.GetValues<HomeCard>()
            : JsonSerializer.Deserialize<List<string>>(cards)!.Select(Enum.Parse<HomeCard>).ToList();
    }

    public Task SaveAsync(Guid userId, IReadOnlyList<HomeCard> cards, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into home_layout (user_id, cards) values (@userId, @cards)
                on conflict (user_id) do update set cards = excluded.cards
                """,
                new { userId, cards = JsonSerializer.Serialize(cards.Select(card => card.ToString())) },
                transaction),
            cancellationToken);
}
