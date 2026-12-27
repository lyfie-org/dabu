using Dabu.Core.Audit;

namespace Dabu.Core.Mail;

public interface IAlertStore
{
    Task<bool> AddAsync(MailAlert alert, CancellationToken cancellationToken);

    Task<Guid?> AccountForAsync(Guid householdId, string formatId, string hint, CancellationToken cancellationToken);

    Task PlaceAsync(Guid householdId, string formatId, string hint, Guid accountId, Actor actor, CancellationToken cancellationToken);

    Task<IReadOnlyList<MailAlert>> WaitingAsync(Guid householdId, string formatId, string hint, CancellationToken cancellationToken);

    Task<IReadOnlyList<UnplacedAlerts>> UnplacedAsync(Guid userId, CancellationToken cancellationToken);

    Task MarkImportedAsync(Guid alertId, Guid batchId, CancellationToken cancellationToken);
}
