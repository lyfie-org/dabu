namespace Dabu.Core.Recurring;

public sealed record Charge(Guid EntryId, Guid AccountId, DateOnly BookedOn, string? Payee, long Amount, string Currency, bool Transfer = false)
{
    public string? PayeeKey { get; } = Rules.PayeeKey.Of(Payee);
}
