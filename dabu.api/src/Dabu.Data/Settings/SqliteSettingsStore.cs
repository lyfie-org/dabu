using Dabu.Core.Audit;
using Dabu.Core.Settings;
using Dabu.Data.Audit;
using Dapper;

namespace Dabu.Data.Settings;

internal sealed class SqliteSettingsStore(SqliteDatabase database, SqliteWriter writer, TimeProvider time) : ISettingsStore
{
    public async Task<PersonalSettings> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var settings = await connection.QuerySingleOrDefaultAsync<PersonalSettings>(new CommandDefinition(
            """
            select locale, base_currency, date_format, week_start, month_start_day, financial_year_start_month
            from user_settings
            where user_id = @userId
            """,
            new { userId },
            cancellationToken: cancellationToken));
        return settings ?? PersonalSettings.Defaults;
    }

    public Task SaveAsync(Guid userId, PersonalSettings settings, Actor actor, CancellationToken cancellationToken) =>
        writer.WriteAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync(
                """
                insert into user_settings (user_id, locale, base_currency, date_format, week_start, month_start_day, financial_year_start_month)
                values (@userId, @Locale, @BaseCurrency, @DateFormat, @WeekStart, @MonthStartDay, @FinancialYearStartMonth)
                on conflict (user_id) do update set
                    locale = excluded.locale,
                    base_currency = excluded.base_currency,
                    date_format = excluded.date_format,
                    week_start = excluded.week_start,
                    month_start_day = excluded.month_start_day,
                    financial_year_start_month = excluded.financial_year_start_month
                """,
                new
                {
                    userId,
                    settings.Locale,
                    settings.BaseCurrency,
                    settings.DateFormat,
                    settings.WeekStart,
                    settings.MonthStartDay,
                    settings.FinancialYearStartMonth,
                },
                transaction);
            await AuditTrail.AppendAsync(connection, transaction, time.GetUtcNow(), actor, "settings.changed");
        }, cancellationToken);
}
