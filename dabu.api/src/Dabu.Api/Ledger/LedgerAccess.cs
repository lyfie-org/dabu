using Dabu.Api.Accounts;
using Dabu.Core.Ledger;
using Dabu.Core.Users;

namespace Dabu.Api.Ledger;

public sealed record LedgerAccess(User User, IReadOnlyList<Account> Accounts, IReadOnlySet<Guid> CategoryIds)
{
    public IReadOnlyDictionary<Guid, Account> OpenAccounts { get; } =
        Accounts.Where(account => account.ClosedAt is null).ToDictionary(account => account.Id);

    public static async Task<LedgerAccess> LoadAsync(
        HttpContext context,
        IUserStore users,
        IAccountStore accounts,
        ICategoryStore categories,
        CancellationToken cancellationToken)
    {
        var user = await CurrentUsers.RequireAsync(context, users, cancellationToken);
        var visible = await accounts.ListVisibleAsync(user.Id, cancellationToken);
        var categoryIds = (await categories.ListAsync(user.HouseholdId, cancellationToken)).Select(category => category.Id).ToHashSet();
        return new LedgerAccess(user, visible, categoryIds);
    }

    public bool CanSee(Entry entry) =>
        entry.HouseholdId == User.HouseholdId
        && entry.Postings
            .Where(posting => posting.AccountId is not null)
            .All(posting => Accounts.Any(account => account.Id == posting.AccountId));
}
