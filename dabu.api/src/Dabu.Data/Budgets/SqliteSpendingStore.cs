using Dabu.Core.Budgets;
using Dapper;

namespace Dabu.Data.Budgets;

internal sealed class SqliteSpendingStore(SqliteDatabase database) : ISpendingStore
{
    private const string OnlyVisibleEntries =
        """
        and entry_id not in (
            select entry_id from posting
            where account_id in (select id from account where household_id = @HouseholdId and id not in @accountIds)
                and booked_on between @from and @to)
        """;

    public async Task<IReadOnlyList<SpendingTotal>> ByCategoryAsync(
        SpendingScope scope,
        IReadOnlyCollection<Guid> categoryIds,
        DateOnly from,
        DateOnly to,
        int monthStartDay,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var totals = await connection.QueryAsync<CategoryTotal>(new CommandDefinition(
            $"""
            select category_id,
                cast(substr(booked_on, 1, 4) || substr(booked_on, 6, 2) as integer) as month,
                cast(substr(booked_on, 9, 2) as integer) >= @monthStartDay as started,
                currency,
                sum(minor_units) as minor_units
            from posting
            where category_id in @categoryIds and booked_on between @from and @to
            {OnlyVisibleEntries}
            group by 1, 2, 3, 4
            """,
            new
            {
                scope.HouseholdId,
                categoryIds = GuidKeys.Of(categoryIds),
                from,
                to,
                monthStartDay,
                accountIds = GuidKeys.Of(scope.VisibleAccountIds),
            },
            cancellationToken: cancellationToken));
        return totals.Select(total => total.ToSpending(monthStartDay)).ToList();
    }

    public async Task<IReadOnlyList<SpendingTotal>> UncategorizedAsync(
        SpendingScope scope,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        var totals = await connection.QueryAsync<UncategorizedTotal>(new CommandDefinition(
            $"""
            select currency, sum(minor_units) as minor_units
            from posting
            where kind = 'uncategorized' and household_id = @HouseholdId and booked_on between @from and @to
            {OnlyVisibleEntries}
            group by currency, posting.minor_units > 0
            """,
            new { scope.HouseholdId, from, to, accountIds = GuidKeys.Of(scope.VisibleAccountIds) },
            cancellationToken: cancellationToken));
        return totals.Select(total => new SpendingTotal(null, (from.Year * 100) + from.Month, total.Currency, total.MinorUnits)).ToList();
    }

    private sealed class UncategorizedTotal
    {
        public string Currency { get; init; } = "";

        public long MinorUnits { get; init; }
    }

    private sealed class CategoryTotal
    {
        public Guid CategoryId { get; init; }

        public int Month { get; init; }

        public bool Started { get; init; }

        public string Currency { get; init; } = "";

        public long MinorUnits { get; init; }

        public SpendingTotal ToSpending(int monthStartDay)
        {
            var period = MonthPeriod.FromKey(Month, monthStartDay);
            return new SpendingTotal(CategoryId, Started ? period.Key : period.Add(-1).Key, Currency, MinorUnits);
        }
    }
}
