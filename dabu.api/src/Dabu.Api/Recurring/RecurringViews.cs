using Dabu.Api.Ledger;
using Dabu.Core.Recurring;

namespace Dabu.Api.Recurring;

public sealed record ChargeView(Guid EntryId, DateOnly BookedOn, AmountView Amount)
{
    public static ChargeView From(Charge charge) => new(charge.EntryId, charge.BookedOn, AmountView.From(charge.Amount, charge.Currency));
}

public sealed record BillView(
    Guid ItemId,
    string Name,
    Guid AccountId,
    DateOnly DueOn,
    BillStatus Status,
    AmountView Expected,
    ChargeView? Paid,
    bool PriceChanged,
    ChargeView? Refund)
{
    public static BillView From(Bill bill) =>
        new(
            bill.Item.Id,
            bill.Item.Name,
            bill.Item.AccountId,
            bill.DueOn,
            bill.Status,
            AmountView.From(bill.Item.Amount, bill.Item.Currency),
            bill.Paid is null ? null : ChargeView.From(bill.Paid),
            bill.PriceChanged,
            bill.Refund is null ? null : ChargeView.From(bill.Refund));
}

public sealed record RecurringView(
    Guid Id,
    Guid AccountId,
    string Name,
    string PayeeKey,
    Guid? CategoryId,
    AmountView Amount,
    Cadence Cadence,
    DateOnly FirstDue,
    int TolerancePercent,
    BillView? Next,
    BillView? Last);

public sealed record CandidateView(
    Guid AccountId,
    string Name,
    string PayeeKey,
    AmountView Amount,
    Cadence Cadence,
    DateOnly NextDue,
    int Seen,
    int TolerancePercent)
{
    public static CandidateView From(RecurringCandidate candidate) =>
        new(
            candidate.AccountId,
            candidate.Name,
            candidate.PayeeKey,
            AmountView.From(candidate.Amount, candidate.Currency),
            candidate.Cadence,
            candidate.NextDue,
            candidate.Seen,
            candidate.TolerancePercent);
}

public sealed record RecurringPage(IReadOnlyList<RecurringView> Items, IReadOnlyList<CandidateView> Suggestions);
