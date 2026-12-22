using Dabu.Core.Audit;
using Dabu.Core.Money;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Money;

internal sealed class SqliteRateStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : IRateStore
{
    public async Task<IReadOnlyList<ExchangeRate>> LatestAsync(DateOnly onOrBefore, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<RateRow>(new CommandDefinition(
            """
            select exchange_rate.base, exchange_rate.quote, exchange_rate.on_date, exchange_rate.source, exchange_rate.rate_scaled
            from exchange_rate
            join (
                select base, quote, source, max(on_date) as on_date
                from exchange_rate
                where on_date <= @onOrBefore
                group by base, quote, source) latest
                on latest.base = exchange_rate.base
                and latest.quote = exchange_rate.quote
                and latest.source = exchange_rate.source
                and latest.on_date = exchange_rate.on_date
            """,
            new { onOrBefore },
            cancellationToken: cancellationToken));
        return rows.Select(row => row.ToRate()).ToList();
    }

    public async Task<IReadOnlyList<ExchangeRate>> ManualAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<RateRow>(new CommandDefinition(
            "select base, quote, on_date, source, rate_scaled from exchange_rate where source = 'manual' order by on_date desc, base, quote",
            cancellationToken: cancellationToken));
        return rows.Select(row => row.ToRate()).ToList();
    }

    public Task SaveFetchedAsync(IReadOnlyList<ExchangeRate> rates, CancellationToken cancellationToken) =>
        writer.WriteAsync(
            (connection, transaction) => connection.ExecuteAsync(
                """
                insert into exchange_rate (base, quote, on_date, source, rate_scaled, recorded_at)
                values (@Base, @Quote, @On, 'fetched', @RateScaled, @RecordedAt)
                on conflict (base, quote, source, on_date) do update set rate_scaled = excluded.rate_scaled, recorded_at = excluded.recorded_at
                """,
                rates.Select(rate => new
                {
                    rate.Base,
                    rate.Quote,
                    rate.On,
                    RateScaled = FixedPoint.FromDecimal(rate.Rate, FixedPoint.RateScale),
                    RecordedAt = time.GetUtcNow(),
                }),
                transaction),
            cancellationToken);

    public Task SaveManualAsync(ExchangeRate rate, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var now = time.GetUtcNow();
            await connection.ExecuteAsync(
                """
                insert into exchange_rate (base, quote, on_date, source, rate_scaled, recorded_at, recorded_by)
                values (@Base, @Quote, @On, 'manual', @RateScaled, @now, @UserId)
                on conflict (base, quote, source, on_date) do update set
                    rate_scaled = excluded.rate_scaled,
                    recorded_at = excluded.recorded_at,
                    recorded_by = excluded.recorded_by
                """,
                new { rate.Base, rate.Quote, rate.On, RateScaled = FixedPoint.FromDecimal(rate.Rate, FixedPoint.RateScale), now, actor.UserId },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, now, actor, "rate.saved", $"{rate.Base}/{rate.Quote} {rate.On:yyyy-MM-dd}");
        }, cancellationToken);

    public Task<bool> RemoveManualAsync(string baseCurrency, string quote, DateOnly on, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            var removed = await connection.ExecuteAsync(
                "delete from exchange_rate where base = @baseCurrency and quote = @quote and source = 'manual' and on_date = @on",
                new { baseCurrency, quote, on },
                transaction) == 1;
            if (removed)
            {
                await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "rate.removed", $"{baseCurrency}/{quote} {on:yyyy-MM-dd}");
            }

            return removed;
        }, cancellationToken);

    private sealed record RateRow(string Base, string Quote, DateOnly OnDate, string Source, long RateScaled)
    {
        public ExchangeRate ToRate() =>
            new(Base, Quote, OnDate, FixedPoint.ToDecimal(RateScaled, FixedPoint.RateScale), Source == "manual" ? RateSource.Manual : RateSource.Fetched);
    }
}
