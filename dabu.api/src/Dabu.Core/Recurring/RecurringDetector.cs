namespace Dabu.Core.Recurring;

public static class RecurringDetector
{
    private const int LeastOccurrences = 3;
    private const double IntervalSpread = 0.25;
    private const double AmountSpread = 0.25;

    public static IReadOnlyList<RecurringCandidate> Detect(IEnumerable<Charge> charges, ISet<(Guid AccountId, string PayeeKey)> known)
    {
        var candidates = new List<RecurringCandidate>();
        foreach (var group in charges.Where(charge => charge.PayeeKey is not null && !(charge.Transfer && charge.Amount > 0)).GroupBy(charge => (charge.AccountId, Key: charge.PayeeKey!, Out: charge.Amount < 0)))
        {
            if (known.Contains((group.Key.AccountId, group.Key.Key)))
            {
                continue;
            }

            var ordered = group.OrderBy(charge => charge.BookedOn).ToList();
            if (ordered.Count >= LeastOccurrences && Candidate(ordered) is { } candidate)
            {
                candidates.Add(candidate);
            }
        }

        return candidates.OrderBy(candidate => candidate.NextDue).ToList();
    }

    private static RecurringCandidate? Candidate(List<Charge> ordered)
    {
        var intervals = ordered.Zip(ordered.Skip(1), (earlier, later) => (double)later.BookedOn.DayNumber - earlier.BookedOn.DayNumber).ToList();
        var typicalInterval = Median(intervals);
        if (typicalInterval == 0 || CadenceDates.FromInterval(typicalInterval) is not { } cadence
            || intervals.Any(interval => Math.Abs(interval - typicalInterval) > typicalInterval * IntervalSpread))
        {
            return null;
        }

        var typicalAmount = Median(ordered.Select(charge => (double)charge.Amount).ToList());
        if (ordered.Any(charge => Math.Abs(charge.Amount - typicalAmount) > Math.Abs(typicalAmount) * AmountSpread))
        {
            return null;
        }

        var latest = ordered[^1];
        var priceSteps = ordered.Zip(ordered.Skip(1), (earlier, later) => earlier.Amount != later.Amount).Count(changed => changed);
        var spread = priceSteps <= 1 ? 0 : ordered.Max(charge => Math.Abs(charge.Amount - latest.Amount) / Math.Abs((double)latest.Amount));
        return new RecurringCandidate(
            latest.AccountId,
            latest.Payee ?? latest.PayeeKey!,
            latest.PayeeKey!,
            latest.Amount,
            latest.Currency,
            cadence,
            cadence.Nth(latest.BookedOn, 1),
            ordered.Count,
            spread == 0 ? 0 : (int)Math.Ceiling(spread * 100) + 5);
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
    }
}
