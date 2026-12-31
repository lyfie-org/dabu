using Dabu.Core.Audit;
using Dabu.Core.Budgets;
using Dabu.Core.Home;
using Dabu.Core.Imports;
using Dabu.Core.Jobs;
using Dabu.Core.Ledger;
using Dabu.Core.Mail;
using Dabu.Core.Money;
using Dabu.Core.Recurring;
using Dabu.Core.Rules;
using Dabu.Core.Security;
using Dabu.Core.Settings;
using Dabu.Core.Statements;
using Dabu.Core.Updates;
using Dabu.Core.Users;
using Dabu.Data.Audit;
using Dabu.Data.Budgets;
using Dabu.Data.Home;
using Dabu.Data.Imports;
using Dabu.Data.Jobs;
using Dabu.Data.Ledger;
using Dabu.Data.Mail;
using Dabu.Data.Migrations;
using Dabu.Data.Money;
using Dabu.Data.Recurring;
using Dabu.Data.Rules;
using Dabu.Data.Security;
using Dabu.Data.Settings;
using Dabu.Data.Statements;
using Dabu.Data.Storage;
using Dabu.Data.Updates;
using Dabu.Data.Users;
using Microsoft.AspNetCore.Authentication.Cookies;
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
        services.AddSingleton<SqliteWriter>();
        services.AddSingleton<Migrator>();
        services.AddSingleton<IAuditLog, SqliteAuditLog>();
        services.AddSingleton<IUserStore, SqliteUserStore>();
        services.AddSingleton<SqliteSessionStore>();
        services.AddSingleton<ISessionStore>(provider => provider.GetRequiredService<SqliteSessionStore>());
        services.AddSingleton<ITicketStore>(provider => provider.GetRequiredService<SqliteSessionStore>());
        services.AddSingleton<ISignInThrottle, SqliteSignInThrottle>();
        services.AddSingleton<ISettingsStore, SqliteSettingsStore>();
        services.AddSingleton<IJobQueue, SqliteJobQueue>();
        services.AddSingleton<IHousekeeping, SqliteHousekeeping>();
        services.AddSingleton<IUpdateStatusStore, SqliteUpdateStatusStore>();
        services.AddSingleton<ITwoFactorStore, SqliteTwoFactorStore>();
        services.AddSingleton<IAuthChallengeStore, SqliteAuthChallengeStore>();
        services.AddSingleton<IPasskeyStore, SqlitePasskeyStore>();
        services.AddSingleton<IExternalLoginStore, SqliteExternalLoginStore>();
        services.AddSingleton<IAccountStore, SqliteAccountStore>();
        services.AddSingleton<ICategoryStore, SqliteCategoryStore>();
        services.AddSingleton<IEntryStore, SqliteEntryStore>();
        services.AddSingleton<IRateStore, SqliteRateStore>();
        services.AddSingleton<IHoldingStore, SqliteHoldingStore>();
        services.AddSingleton<BlobStore>();
        services.AddSingleton<IImportStore, SqliteImportStore>();
        services.AddSingleton<IImportProfileStore, SqliteImportProfileStore>();
        services.AddSingleton<IStatementStore, SqliteStatementStore>();
        services.AddSingleton<SecretBox>();
        services.AddSingleton<IMailConnectionStore, SqliteMailConnectionStore>();
        services.AddSingleton<IAlertStore, SqliteAlertStore>();
        services.AddSingleton<IRuleStore, SqliteRuleStore>();
        services.AddSingleton<IRecurringStore, SqliteRecurringStore>();
        services.AddSingleton<IBudgetStore, SqliteBudgetStore>();
        services.AddSingleton<ISpendingStore, SqliteSpendingStore>();
        services.AddSingleton<IHomeLayoutStore, SqliteHomeLayoutStore>();

        services.AddSingleton<SqliteXmlRepository>();
        services.AddDataProtection().SetApplicationName("dabu");
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider =>
            new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = provider.GetRequiredService<SqliteXmlRepository>()));

        return services;
    }
}
