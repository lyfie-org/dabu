namespace Dabu.Core.Ledger;

public sealed record SearchPage(IReadOnlyList<Entry> Entries, long? Next);
