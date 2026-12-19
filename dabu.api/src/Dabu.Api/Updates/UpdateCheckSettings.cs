namespace Dabu.Api.Updates;

public sealed record UpdateCheckSettings(bool Enabled)
{
    public static UpdateCheckSettings From(IConfiguration configuration, IHostEnvironment environment) =>
        new(!environment.IsDevelopment() && configuration.GetValue("UPDATE_CHECK", true));
}
