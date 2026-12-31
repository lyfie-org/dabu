import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { CaretRight, Plus } from '@phosphor-icons/react';
import { accountKind } from '../accountKinds';
import { api, type Account, type Reconciliation } from '../api';
import { useAppData } from '../AppData';
import { Sheet } from '../components/Sheet';
import { formatDate } from '../dates';
import { formatAmount } from '../money';
import { AccountForm } from './AccountForm';

export function AccountsScreen() {
  const { accounts } = useAppData();
  const [adding, setAdding] = useState(false);
  const [checks, setChecks] = useState<Map<string, Reconciliation>>(new Map());
  const open = accounts.filter((account) => !account.closed);
  const closed = accounts.filter((account) => account.closed);

  useEffect(() => {
    api
      .reconciliations()
      .then((loaded) => setChecks(new Map(loaded.map((reconciliation) => [reconciliation.accountId, reconciliation]))))
      .catch(() => setChecks(new Map()));
  }, [accounts]);

  return (
    <>
      <div className="page-head">
        <h1>Accounts</h1>
        <button className="button button-primary" type="button" onClick={() => setAdding(true)}>
          <Plus size={18} />
          Add account
        </button>
      </div>

      {open.length === 0 && <p className="lead">Add your bank, card or cash to get started.</p>}
      {open.length > 0 && <AccountList accounts={open} checks={checks} />}
      {closed.length > 0 && (
        <section className="section" aria-labelledby="closed-accounts">
          <h2 id="closed-accounts" className="section-title">
            Closed
          </h2>
          <AccountList accounts={closed} checks={checks} />
        </section>
      )}

      {adding && (
        <Sheet title="New account" onClosed={() => setAdding(false)}>
          {(close) => <AccountForm submitLabel="Add account" onAdded={close} />}
        </Sheet>
      )}
    </>
  );
}

function AccountList({ accounts, checks }: { accounts: Account[]; checks: Map<string, Reconciliation> }) {
  const { locale } = useAppData();

  return (
    <ul className="rows group">
      {accounts.map((account) => {
        const { icon: KindIcon, label } = accountKind(account.kind);
        return (
          <li key={account.id}>
            <Link to={`/accounts/${account.id}`} className="row row-link">
              <span className="row-icon">
                <KindIcon weight="duotone" />
              </span>
              <span className="row-text">
                <span>
                  {account.name}
                  {!account.mine && <span className="badge">Shared with you</span>}
                </span>
                <small>
                  <CheckText check={checks.get(account.id)} fallback={label} />
                </small>
              </span>
              <span className="amount">{formatAmount(account.balances[0]?.amount ?? '0', account.currency, locale)}</span>
              <CaretRight className="row-arrow" size={16} aria-hidden="true" />
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

function CheckText({ check, fallback }: { check: Reconciliation | undefined; fallback: string }) {
  const { settings, locale } = useAppData();
  if (!check?.latest) {
    return fallback;
  }
  const on = formatDate(check.latest.to, settings.dateFormat, locale);
  return check.latest.matches ? (
    `Matches your statement of ${on}`
  ) : (
    <span className="mismatch">Doesn&rsquo;t match your statement of {on}</span>
  );
}
