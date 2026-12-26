namespace Dabu.Core.Imports;

public sealed record StatementPeriod(DateOnly? From, DateOnly To, long? Opening, long Closing)
{
    public static StatementPeriod? FromRunningBalances(IReadOnlyList<StatementLine> lines)
    {
        var balanced = lines.Where(line => line.Problem is null && line.BookedOn is not null && line.Balance is not null).ToList();
        if (balanced.Count == 0)
        {
            return null;
        }

        if (balanced[0].BookedOn > balanced[^1].BookedOn)
        {
            balanced.Reverse();
        }

        var first = balanced[0];
        var last = balanced[^1];
        return new StatementPeriod(first.BookedOn, last.BookedOn!.Value, first.Balance - first.MinorUnits, last.Balance!.Value);
    }
}
