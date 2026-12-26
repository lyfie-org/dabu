namespace Dabu.Core.Imports.Formats;

public sealed record TableColumns(
    string Date,
    string Payee,
    string? Amount = null,
    string? Debit = null,
    string? Credit = null,
    string? Direction = null,
    string? Memo = null,
    string? Reference = null,
    string? Balance = null)
{
    public IEnumerable<string> Named() => new[] { Date, Payee, Amount, Debit, Credit, Direction, Memo, Reference, Balance }.OfType<string>();
}
