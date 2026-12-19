namespace Dabu.Core.Audit;

public interface IAuditLog
{
    Task RecordAsync(Actor actor, string action, string? detail, CancellationToken cancellationToken);
}
