namespace Dabu.Core.Recurring;

public static class BillCalendar
{
    private const int RefundDays = 60;

    public static IReadOnlyList<Bill> Between(RecurringItem item, DateOnly from, DateOnly to, IReadOnlyList<Charge> charges, DateOnly today)
    {
        var candidates = charges
            .Where(charge => charge.AccountId == item.AccountId && charge.PayeeKey == item.PayeeKey)
            .OrderBy(charge => charge.BookedOn)
            .ToList();
        var used = new HashSet<Guid>();
        var bills = new List<Bill>();
        var window = item.Cadence.Window();
        for (var occurrence = 0; ; occurrence++)
        {
            var due = item.Cadence.Nth(item.FirstDue, occurrence);
            if (due > to)
            {
                break;
            }

            var paid = candidates
                .Where(charge => !used.Contains(charge.EntryId) && Math.Sign(charge.Amount) == Math.Sign(item.Amount)
                    && Math.Abs(charge.BookedOn.DayNumber - due.DayNumber) <= window)
                .OrderBy(charge => Math.Abs(charge.BookedOn.DayNumber - due.DayNumber))
                .FirstOrDefault();
            if (paid is not null)
            {
                used.Add(paid.EntryId);
            }

            if (due < from)
            {
                continue;
            }

            var refund = paid is null
                ? null
                : candidates.FirstOrDefault(charge => !used.Contains(charge.EntryId) && Math.Sign(charge.Amount) == -Math.Sign(paid.Amount)
                    && Math.Abs(charge.Amount) <= Math.Abs(paid.Amount)
                    && charge.BookedOn >= paid.BookedOn && charge.BookedOn.DayNumber - paid.BookedOn.DayNumber <= RefundDays);
            if (refund is not null)
            {
                used.Add(refund.EntryId);
            }

            bills.Add(new Bill(item, due, Status(due, paid, window, today), paid, paid is not null && !WithinTolerance(item, paid.Amount), refund));
        }

        return bills;
    }

    private static BillStatus Status(DateOnly due, Charge? paid, int window, DateOnly today) =>
        paid is not null ? BillStatus.Paid
        : due > today ? BillStatus.Upcoming
        : today.DayNumber - due.DayNumber <= window ? BillStatus.Due
        : BillStatus.Missed;

    private static bool WithinTolerance(RecurringItem item, long amount) =>
        Math.Abs(amount - item.Amount) <= Math.Abs(item.Amount) * item.TolerancePercent / 100;
}
