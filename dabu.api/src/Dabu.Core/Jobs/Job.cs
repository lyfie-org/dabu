namespace Dabu.Core.Jobs;

public sealed record Job(Guid Id, string Kind, string IdempotencyKey, int Attempts);
