using System.Globalization;
using Dabu.Core.Audit;
using Dabu.Core.Mail;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Mail;

internal sealed class SqliteAlertStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IAlertStore
{
    public Task<bool> AddAsync(MailAlert alert, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            async (connection, transaction) => await connection.ExecuteAsync(
                """
                insert into mail_alert (id, household_id, user_id, format_id, hint, message_id, received_at, file_sha256, booked_on, amount,
                    payee, reference)
                values (@Id, @HouseholdId, @UserId, @FormatId, @Hint, @MessageId, @ReceivedAt, @FileSha256, @BookedOn, @Amount,
                    @Payee, @Reference)
                on conflict (household_id, message_id) do nothing
                """,
                new
                {
                    alert.Id,
                    alert.HouseholdId,
                    alert.UserId,
                    alert.FormatId,
                    alert.Hint,
                    alert.MessageId,
                    alert.ReceivedAt,
                    alert.FileSha256,
                    alert.BookedOn,
                    Amount = alert.Amount.ToString(CultureInfo.InvariantCulture),
                    alert.Payee,
                    alert.Reference,
                },
                transaction) == 1,
            cancellationToken);

    public async Task<Guid?> AccountForAsync(Guid householdId, string formatId, string hint, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<Guid?>(new CommandDefinition(
            "select account_id from alert_account where household_id = @householdId and format_id = @formatId and hint = @hint",
            new { householdId, formatId, hint },
            cancellationToken: cancellationToken));
    }

    public Task PlaceAsync(Guid householdId, string formatId, string hint, Guid accountId, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into alert_account (household_id, format_id, hint, account_id) values (@householdId, @formatId, @hint, @accountId)
                on conflict (household_id, format_id, hint) do update set account_id = excluded.account_id
                """,
                new { householdId, formatId, hint, accountId },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "alert.placed", $"{formatId}:{hint}");
        }, cancellationToken);

    public async Task<IReadOnlyList<MailAlert>> WaitingAsync(Guid householdId, string formatId, string hint, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var alerts = await connection.QueryAsync<AlertRecord>(new CommandDefinition(
            """
            select id, household_id, user_id, format_id, hint, message_id, received_at, file_sha256, booked_on, amount, payee, reference, batch_id
            from mail_alert
            where household_id = @householdId and format_id = @formatId and hint = @hint and batch_id is null
            order by booked_on, id
            """,
            new { householdId, formatId, hint },
            cancellationToken: cancellationToken));
        return alerts.Select(alert => alert.ToAlert()).ToList();
    }

    public async Task<IReadOnlyList<UnplacedAlerts>> UnplacedAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var groups = await connection.QueryAsync<UnplacedRecord>(new CommandDefinition(
            """
            select format_id, hint, count(*) as count, max(booked_on) as latest
            from mail_alert
            where user_id = @userId and batch_id is null
            group by format_id, hint
            order by format_id, hint
            """,
            new { userId },
            cancellationToken: cancellationToken));
        return groups.Select(group => new UnplacedAlerts(group.FormatId, group.Hint, (int)group.Count, DateOnly.Parse(group.Latest, CultureInfo.InvariantCulture))).ToList();
    }

    public Task MarkImportedAsync(Guid alertId, Guid batchId, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                "update mail_alert set batch_id = @batchId where id = @alertId",
                new { alertId, batchId },
                transaction),
            cancellationToken);

    private sealed class UnplacedRecord
    {
        public string FormatId { get; init; } = "";

        public string Hint { get; init; } = "";

        public long Count { get; init; }

        public string Latest { get; init; } = "";
    }

    private sealed record AlertRecord(
        Guid Id,
        Guid HouseholdId,
        Guid UserId,
        string FormatId,
        string Hint,
        string MessageId,
        DateTimeOffset ReceivedAt,
        string FileSha256,
        DateOnly BookedOn,
        string Amount,
        string? Payee,
        string? Reference,
        Guid? BatchId)
    {
        public MailAlert ToAlert() =>
            new(
                Id,
                HouseholdId,
                UserId,
                FormatId,
                Hint,
                MessageId,
                ReceivedAt,
                FileSha256,
                BookedOn,
                decimal.Parse(Amount, CultureInfo.InvariantCulture),
                Payee,
                Reference,
                BatchId);
    }
}
