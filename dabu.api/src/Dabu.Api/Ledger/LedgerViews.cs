using Dabu.Core.Ledger;
using Dabu.Core.Money;

namespace Dabu.Api.Ledger;

public sealed record CurrencyView(string Code, int Exponent, string Name);

public sealed record AccountView(
    Guid Id,
    string Name,
    string Kind,
    string Currency,
    bool Mine,
    bool Closed,
    IReadOnlyList<AmountView> Balances)
{
    public static AccountView From(Account account, Guid userId, IEnumerable<AccountBalance> balances) =>
        new(
            account.Id,
            account.Name,
            account.Kind.ToString().ToLowerInvariant(),
            account.Currency,
            account.OwnerId == userId,
            account.ClosedAt is not null,
            balances.Select(balance => AmountView.From(balance.MinorUnits, balance.Currency)).ToList());
}

public sealed record AmountView(string Amount, string Currency)
{
    public static AmountView From(long minorUnits, string currency) =>
        new(MinorUnits.Format(minorUnits, Currencies.Find(currency)), currency);
}

public sealed record CategoryView(Guid Id, Guid? ParentId, string Name)
{
    public static CategoryView From(Category category) => new(category.Id, category.ParentId, category.Name);
}

public sealed record EntryView(
    Guid Id,
    DateOnly BookedOn,
    string? Payee,
    string? Memo,
    int Revision,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PostingView> Lines)
{
    public static EntryView From(Entry entry) =>
        new(
            entry.Id,
            entry.BookedOn,
            entry.Payee,
            entry.Memo,
            entry.Revision,
            entry.Tags,
            entry.Postings.Select(PostingView.From).ToList());
}

public sealed record PostingView(string Kind, Guid? AccountId, Guid? CategoryId, string Amount, string Currency)
{
    public static PostingView From(Posting posting) =>
        new(
            posting.Kind.ToString().ToLowerInvariant(),
            posting.AccountId,
            posting.CategoryId,
            MinorUnits.Format(posting.MinorUnits, Currencies.Find(posting.Currency)),
            posting.Currency);
}

public sealed record RevisionView(int Revision, string Change, DateTimeOffset RecordedAt, Guid? RecordedBy);
