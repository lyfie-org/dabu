namespace Dabu.Core.Imports;

public sealed record ReportedBalances(DateOnly? From, decimal? Opening, DateOnly? To, decimal? Closing)
{
    public static ReportedBalances None { get; } = new(null, null, null, null);
}
