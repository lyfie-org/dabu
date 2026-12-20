namespace Dabu.Core.Ledger;

public sealed record MonthTotal(string TargetKind, Guid TargetId, string Currency, int Month, long MinorUnits, int Postings);
