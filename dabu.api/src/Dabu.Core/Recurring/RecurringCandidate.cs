namespace Dabu.Core.Recurring;

public sealed record RecurringCandidate(
    Guid AccountId,
    string Name,
    string PayeeKey,
    long Amount,
    string Currency,
    Cadence Cadence,
    DateOnly NextDue,
    int Seen,
    int TolerancePercent);
