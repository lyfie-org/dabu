import { Link } from 'react-router';
import type { NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';
import { formatAmount } from '../../money';
import { owedShare } from './homeText';

type NetWorthCardProps = {
  worth: NetWorth | undefined;
  failure: string | undefined;
  onCurrencyChange: (currency: string) => void;
};

export function NetWorthCard({ worth, failure, onCurrencyChange }: NetWorthCardProps) {
  const { accounts, settings, locale } = useAppData();
  const currencies = [
    ...new Set([settings.baseCurrency, ...accounts.map((account) => account.currency)].filter((code): code is string => !!code)),
  ];

  if (!worth) {
    return (
      <section className="card card-hero" aria-label="Net worth">
        {failure ? (
          <p className="error" role="alert">
            Net worth could not load: {failure}
          </p>
        ) : (
          <p className="faint">Adding up your accounts&hellip;</p>
        )}
      </section>
    );
  }

  const share = owedShare(worth.assets, worth.liabilities);

  return (
    <section className="card card-hero" aria-label="Net worth">
      <div className="card-head">
        <p className="eyebrow">Net worth on {formatDate(worth.on, settings.dateFormat, locale)}</p>
        {currencies.length > 1 && (
          <label className="currency-pick">
            <span className="visually-hidden">Show in</span>
            <select value={worth.currency} onChange={(event) => onCurrencyChange(event.target.value)}>
              {currencies.map((code) => (
                <option key={code} value={code}>
                  {code}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>

      <p className="hero-figure">{formatAmount(worth.total.amount, worth.currency, locale)}</p>

      <div className="worth-balance" aria-hidden="true">
        <span style={{ flexGrow: 1 - share }} />
        <span style={{ flexGrow: share }} />
      </div>

      <dl className="worth-split">
        <div>
          <dt>
            <span className="swatch swatch-have" />
            What you have
          </dt>
          <dd className="amount">{formatAmount(worth.assets.amount, worth.currency, locale)}</dd>
        </div>
        <div>
          <dt>
            <span className="swatch swatch-owe" />
            What you owe
          </dt>
          <dd className="amount">{formatAmount(worth.liabilities.amount, worth.currency, locale)}</dd>
        </div>
      </dl>

      {worth.missingRates.length > 0 && (
        <p className="notice" role="status">
          Not included: accounts in {worth.missingRates.join(', ')}, because there is no exchange rate to {worth.currency}.{' '}
          <Link to={`/rates?to=${worth.currency}`}>Add a rate</Link>
        </p>
      )}
    </section>
  );
}
