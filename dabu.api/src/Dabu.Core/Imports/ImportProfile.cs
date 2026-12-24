namespace Dabu.Core.Imports;

public sealed record ImportProfile(Guid Id, Guid HouseholdId, string Name, ColumnMapping Mapping, DateTimeOffset UpdatedAt);
