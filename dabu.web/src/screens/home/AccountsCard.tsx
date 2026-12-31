import { Link } from 'react-router';
import { CaretRight } from '@phosphor-icons/react';
import { accountKind } from '../../accountKinds';
import type { NetWorth } from '../../api';
import { useAppData } from '../../AppData';
import { formatAmount } from '../../money';

export function AccountsCard({ worth }: { worth: NetWorth | undefined }) {
  const { locale } = useAppData();

  return (
    <section className="card" aria-labelledby="accounts-heading">
      <div className="card-head">
        <h2 id="accounts-heading">Accounts</h2>
        <Link to="/accounts" className="card-link">
          See all
          <CaretRight size={14} aria-hidden="true" />
        </Link>
      </div>
      <ul className="rows">
        {worth?.accounts.map((line) => {
          const { icon: KindIcon } = accountKind(line.kind);
          const foreign = line.value.currency !== worth.currency;
          return (
            <li key={line.accountId}>
              <Link to={`/accounts/${line.accountId}`} className="row row-link">
                <span className="row-icon">
                  <KindIcon weight="duotone" />
                </span>
                <span className="row-text">{line.name}</span>
                <span className="row-value">
                  <span className="amount">{formatAmount(line.value.amount, line.value.currency, locale)}</span>
                  {foreign && (
                    <small className="amount">
                      {line.converted ? formatAmount(line.converted.amount, line.converted.currency, locale) : 'No rate yet'}
                    </small>
                  )}
                </span>
              </Link>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
