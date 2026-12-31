import { Link } from 'react-router';
import type { NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { HelpTip } from '../../components/HelpTip';
import { Select } from '../../components/Select';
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
            Your net worth couldn&rsquo;t be loaded. {failure}
          </p>
        ) : (
          <p className="faint">Adding it up&hellip;</p>
        )}
      </section>
    );
  }

  const share = owedShare(worth.assets, worth.liabilities);

  return (
    <section className="card card-hero" aria-label="Net worth">
      <div className="card-head">
        <div className="hero-label">
          Net worth
          <HelpTip about="net worth">Everything you have, minus everything you owe, across all your accounts.</HelpTip>
        </div>
        {currencies.length > 1 && (
          <Select
            label="Show in"
            size="small"
            options={currencies.map((code) => ({ value: code, label: code }))}
            value={worth.currency}
            onChange={onCurrencyChange}
          />
        )}
      </div>

      <p className="hero-figure">{formatAmount(worth.total.amount, worth.currency, locale)}</p>

      <div className="worth-balance" aria-hidden="true">
        {share < 1 && <span className="swatch-have" style={{ flexGrow: 1 - share }} />}
        {share > 0 && <span className="swatch-owe" style={{ flexGrow: share }} />}
      </div>

      <dl className="worth-split">
        <div>
          <dt>
            <span className="swatch swatch-have" />
            You have
          </dt>
          <dd className="amount">{formatAmount(worth.assets.amount, worth.currency, locale)}</dd>
        </div>
        <div>
          <dt>
            <span className="swatch swatch-owe" />
            You owe
          </dt>
          <dd className="amount">{formatAmount(worth.liabilities.amount, worth.currency, locale)}</dd>
        </div>
      </dl>

      {worth.missingRates.length > 0 && (
        <p className="notice" role="status">
          Your {worth.missingRates.join(' and ')} money isn&rsquo;t counted yet.{' '}
          <Link to={`/rates?to=${worth.currency}`}>Add an exchange rate</Link>
        </p>
      )}
    </section>
  );
}
