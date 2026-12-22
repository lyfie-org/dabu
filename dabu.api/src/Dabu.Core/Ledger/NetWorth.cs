using Dabu.Core.Money;

namespace Dabu.Core.Ledger;

public sealed record NetWorthLine(Account Account, long BalanceMinorUnits, long HoldingsMinorUnits, Conversion? Converted)
{
    public long NativeMinorUnits => BalanceMinorUnits + HoldingsMinorUnits;
}

public sealed record NetWorthReport(
    string Currency,
    DateOnly On,
    IReadOnlyList<NetWorthLine> Lines,
    long Assets,
    long Liabilities,
    IReadOnlyList<string> MissingRates)
{
    public long Total => Assets + Liabilities;
}

public static class NetWorth
{
    public static NetWorthReport Calculate(
        IEnumerable<Account> accounts,
        IEnumerable<AccountBalance> balances,
        IEnumerable<Holding> holdings,
        RateBook rates,
        string currency,
        DateOnly on)
    {
        var balanceByAccount = balances.ToLookup(balance => balance.AccountId);
        var holdingsByAccount = holdings.ToLookup(holding => holding.AccountId);
        var lines = new List<NetWorthLine>();
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        long assets = 0;
        long liabilities = 0;

        foreach (var account in accounts.Where(account => account.ClosedAt is null))
        {
            var accountCurrency = Currencies.Find(account.Currency);
            var balance = balanceByAccount[account.Id].Where(item => item.Currency == account.Currency).Sum(item => item.MinorUnits);
            var held = holdingsByAccount[account.Id].Sum(holding => holding.ValueIn(accountCurrency));
            var converted = rates.Convert(balance + held, account.Currency, currency, on);
            lines.Add(new NetWorthLine(account, balance, held, converted));

            if (converted is null)
            {
                missing.Add(account.Currency);
            }
            else if (converted.MinorUnits >= 0)
            {
                assets = checked(assets + converted.MinorUnits);
            }
            else
            {
                liabilities = checked(liabilities + converted.MinorUnits);
            }
        }

        return new NetWorthReport(currency, on, lines, assets, liabilities, missing.ToList());
    }
}
