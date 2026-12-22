namespace Dabu.Core.Ledger;

public sealed record EntryFilter(DateOnly? From, DateOnly? To, IReadOnlyCollection<Guid> CategoryIds, bool UncategorizedOnly)
{
    public static EntryFilter None { get; } = new(null, null, [], false);

    public bool IsEmpty => From is null && To is null && CategoryIds.Count == 0 && !UncategorizedOnly;
}
