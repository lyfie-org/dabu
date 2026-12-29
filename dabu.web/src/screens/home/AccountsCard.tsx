import { Link } from 'react-router';
import { Bank, ChartLineUp, CreditCard, Diamond, HandCoins, Wallet, type Icon } from '@phosphor-icons/react';
import type { AccountKind, NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { formatAmount } from '../../money';

const kindIcons: Record<AccountKind, Icon> = {
  bank: Bank,
  card: CreditCard,
  cash: Wallet,
  loan: HandCoins,
  asset: Diamond,
  investment: ChartLineUp,
};

export function AccountsCard({ worth }: { worth: NetWorth | undefined }) {
  const { locale } = useAppData();

  return (
    <section className="card card-accounts" aria-labelledby="accounts-heading">
      <div className="card-head">
        <h2 id="accounts-heading">Accounts</h2>
        <Link to="/accounts" className="card-link">
          All accounts
        </Link>
      </div>
      <ul className="account-rows">
        {worth?.accounts.map((line) => {
          const KindIcon = kindIcons[line.kind];
          const foreign = line.value.currency !== worth.currency;
          return (
            <li key={line.accountId}>
              <span className="account-icon">
                <KindIcon />
              </span>
              <span className="account-row-name">
                <Link to={`/accounts/${line.accountId}`}>{line.name}</Link>
                {line.holdings && (
                  <small>Includes holdings worth {formatAmount(line.holdings.amount, line.holdings.currency, locale)}</small>
                )}
              </span>
              <span className="account-row-value">
                <span className="amount">{formatAmount(line.value.amount, line.value.currency, locale)}</span>
                {foreign && (
                  <small className="amount">
                    {line.converted ? formatAmount(line.converted.amount, line.converted.currency, locale) : 'Rate unavailable'}
                  </small>
                )}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
