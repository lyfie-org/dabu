using Dabu.Core.Audit;

namespace Dabu.Core.Settings;

public interface ISettingsStore
{
    Task<PersonalSettings> GetAsync(Guid userId, CancellationToken cancellationToken);

    Task SaveAsync(Guid userId, PersonalSettings settings, Actor actor, CancellationToken cancellationToken);
}
