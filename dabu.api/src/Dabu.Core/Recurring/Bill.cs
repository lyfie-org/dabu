namespace Dabu.Core.Recurring;

public sealed record Bill(RecurringItem Item, DateOnly DueOn, BillStatus Status, Charge? Paid, bool PriceChanged, Charge? Refund);
