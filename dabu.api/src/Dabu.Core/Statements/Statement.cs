namespace Dabu.Core.Statements;

public sealed record Statement(
    Guid Id,
    Guid HouseholdId,
    Guid AccountId,
    Guid? BatchId,
    DateOnly? From,
    DateOnly To,
    long? Opening,
    long Closing,
    string Currency,
    Guid CreatedBy,
    DateTimeOffset CreatedAt);
