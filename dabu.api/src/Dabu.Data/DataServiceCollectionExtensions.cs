using Dabu.Core.Users;
using Dabu.Data.Migrations;
using Dabu.Data.Storage;
using Dabu.Data.Users;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dabu.Data;

public static class DataServiceCollectionExtensions
{
    public static IServiceCollection AddDabuData(this IServiceCollection services, Func<IServiceProvider, DataDirectory> directory)
    {
        services.AddSingleton<DataDirectory>(directory);
        services.AddSingleton<SqliteDatabase>();
        services.AddSingleton<Migrator>();
        services.AddSingleton<IUserStore, SqliteUserStore>();

        services.AddSingleton<SqliteXmlRepository>();
        services.AddDataProtection().SetApplicationName("dabu");
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider =>
            new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = provider.GetRequiredService<SqliteXmlRepository>()));

        return services;
    }
}
