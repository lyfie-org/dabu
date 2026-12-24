import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { api, type NetWorth } from '../api';
import { useAppData } from '../AppData';
import { formatDate } from '../dates';
import { formatAmount, formatRate } from '../money';

export function HomeScreen() {
  const { user, accounts, settings, locale } = useAppData();
  const [currency, setCurrency] = useState<string | null>(null);
  const [worth, setWorth] = useState<NetWorth>();
  const [failure, setFailure] = useState<string>();
  const hasOpenAccounts = accounts.some((account) => !account.closed);
  const currencies = [
    ...new Set([settings.baseCurrency, ...accounts.map((account) => account.currency)].filter((code): code is string => !!code)),
  ];

  useEffect(() => {
    if (!hasOpenAccounts) {
      return;
    }
    api
      .netWorth(currency)
      .then((loaded) => {
        setWorth(loaded);
        setFailure(undefined);
      })
      .catch((problem: unknown) => setFailure(problem instanceof Error ? problem.message : String(problem)));
  }, [currency, accounts, hasOpenAccounts]);

  if (!hasOpenAccounts) {
    return (
      <>
        <h1>Hello, {user.displayName}</h1>
        <p className="lead">
          Start by <Link to="/accounts">adding an account</Link> with today&rsquo;s balance.
        </p>
      </>
    );
  }

  if (!worth) {
    return failure ? (
      <p className="error" role="alert">
        Net worth could not load: {failure}
      </p>
    ) : null;
  }

  return (
    <>
      <div className="panel-row">
        <div>
          <p className="eyebrow">Net worth on {formatDate(worth.on, settings.dateFormat, locale)}</p>
          <h1 className="net-worth">{formatAmount(worth.total.amount, worth.currency, locale)}</h1>
        </div>
        {currencies.length > 1 && (
          <label className="entry-field">
            <span>Show in</span>
            <select value={worth.currency} onChange={(event) => setCurrency(event.target.value)}>
              {currencies.map((code) => (
                <option key={code} value={code}>
                  {code}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>

      <div className="worth-split">
        <p>
          <span className="eyebrow">What you have</span>
          <span className="amount">{formatAmount(worth.assets.amount, worth.currency, locale)}</span>
        </p>
        <p>
          <span className="eyebrow">What you owe</span>
          <span className="amount">{formatAmount(worth.liabilities.amount, worth.currency, locale)}</span>
        </p>
      </div>

      {worth.missingRates.length > 0 && (
        <p className="notice" role="status">
          Not included: accounts in {worth.missingRates.join(', ')}, because there is no exchange rate to {worth.currency}.{' '}
          <Link to={`/rates?to=${worth.currency}`}>Add a rate</Link>
        </p>
      )}

      <table className="ledger-table">
        <thead>
          <tr>
            <th scope="col">Account</th>
            <th scope="col" className="numeric">
              Value
            </th>
            <th scope="col" className="numeric">
              In {worth.currency}
            </th>
          </tr>
        </thead>
        <tbody>
          {worth.accounts.map((line) => (
            <tr key={line.accountId}>
              <td>
                <Link to={`/accounts/${line.accountId}`}>{line.name}</Link>
                {line.holdings && (
                  <div className="row-memo">
                    Includes holdings worth {formatAmount(line.holdings.amount, line.holdings.currency, locale)}
                  </div>
                )}
              </td>
              <td className="numeric amount">{formatAmount(line.value.amount, line.value.currency, locale)}</td>
              <td className="numeric amount">
                {line.converted ? (
                  <>
                    {formatAmount(line.converted.amount, line.converted.currency, locale)}
                    {line.rate && (
                      <div className="row-memo">
                        at {formatRate(line.rate.rate, locale)} on {formatDate(line.rate.on, settings.dateFormat, locale)}
                      </div>
                    )}
                  </>
                ) : (
                  <span className="faint">Rate unavailable</span>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}
