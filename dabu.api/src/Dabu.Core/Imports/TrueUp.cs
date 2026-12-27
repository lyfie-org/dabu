namespace Dabu.Core.Imports;

public sealed record TrueUp(int Matched, IReadOnlyList<(Guid EntryId, DateOnly BookedOn)> EntriesToMove);
