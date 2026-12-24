namespace Dabu.Core.Imports;

public sealed record EvidenceFile(
    Guid HouseholdId,
    string Sha256,
    string Name,
    TableFormat Format,
    long Size,
    Guid UploadedBy,
    DateTimeOffset UploadedAt);
