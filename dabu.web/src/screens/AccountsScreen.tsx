import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router';
import { api, type AccountKind, type Reconciliation } from '../api';
import { useAppData } from '../AppData';
import { Field } from '../components/Field';
import { SelectField } from '../components/SelectField';
import { formatDate, today } from '../dates';
import { uuidv7 } from '../ids';
import { formatAmount, parseTypedAmount } from '../money';

const kindLabels: Record<AccountKind, string> = {
  bank: 'Bank account',
  card: 'Credit card',
  cash: 'Cash',
  loan: 'Loan',
  asset: 'Asset',
  investment: 'Investment',
};

export function AccountsScreen() {
  const data = useAppData();
  const [adding, setAdding] = useState(data.accounts.length === 0);
  const [error, setError] = useState<string>();
  const defaultCurrency = data.settings.baseCurrency ?? 'INR';
  const [checks, setChecks] = useState<Map<string, Reconciliation>>(new Map());

  useEffect(() => {
    api
      .reconciliations()
      .then((loaded) => setChecks(new Map(loaded.map((reconciliation) => [reconciliation.accountId, reconciliation]))))
      .catch(() => setChecks(new Map()));
  }, [data.accounts]);

  function checked(accountId: string) {
    const reconciliation = checks.get(accountId);
    if (!reconciliation?.latest) {
      return { text: 'Not checked', mismatch: false };
    }
    const date = (isoDate: string) => formatDate(isoDate, data.settings.dateFormat, data.locale);
    if (reconciliation.latest.matches) {
      const unverified = reconciliation.unverified === 0 ? '' : ` · ${reconciliation.unverified} unverified`;
      return { text: `Matches statement to ${date(reconciliation.latest.to)}${unverified}`, mismatch: false };
    }
    return { text: `Differs from statement of ${date(reconciliation.latest.to)}`, mismatch: true };
  }

  async function addAccount(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const currency = String(form.get('currency'));
    const openingText = String(form.get('openingBalance')).trim();
    const negative = openingText.startsWith('-');
    const opening = openingText === '' ? null : parseTypedAmount(openingText.replace(/^-/, ''), data.exponentOf(currency), data.locale);
    if (openingText !== '' && opening === null) {
      setError(`Enter the opening balance as an amount in ${currency}.`);
      return;
    }
    try {
      await api.createAccount({
        id: uuidv7(),
        name: String(form.get('name')),
        kind: String(form.get('kind')) as AccountKind,
        currency,
        openingBalance: opening === null ? null : `${negative ? '-' : ''}${opening}`,
        openingOn: String(form.get('openingOn')) || null,
      });
      setError(undefined);
      setAdding(false);
      await data.reloadAccounts();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  return (
    <>
      <div className="panel-row">
        <h1>Accounts</h1>
        {!adding && (
          <button className="button button-primary" type="button" onClick={() => setAdding(true)}>
            Add account
          </button>
        )}
      </div>

      {adding && (
        <form className="settings-section form settings-form" onSubmit={addAccount} aria-label="New account">
          <Field label="Name" name="name" required maxLength={64} autoFocus />
          <SelectField
            label="Kind"
            name="kind"
            options={Object.entries(kindLabels).map(([value, label]) => ({ value, label }))}
            defaultValue="bank"
          />
          <SelectField
            label="Currency"
            name="currency"
            options={data.currencies.map((currency) => ({ value: currency.code, label: `${currency.code} · ${currency.name}` }))}
            defaultValue={defaultCurrency}
          />
          <Field
            label="Balance today"
            name="openingBalance"
            inputMode="decimal"
            hint="Leave empty to start from zero. Use a minus sign for money owed."
          />
          <Field label="Balance on" name="openingOn" type="date" defaultValue={today()} />
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <div className="form-actions">
            <button className="button button-primary" type="submit">
              Add account
            </button>
            {data.accounts.length > 0 && (
              <button className="button button-quiet" type="button" onClick={() => setAdding(false)}>
                Cancel
              </button>
            )}
          </div>
        </form>
      )}

      {data.accounts.length > 0 && (
        <table className="ledger-table accounts-table">
          <thead>
            <tr>
              <th scope="col">Account</th>
              <th scope="col">Kind</th>
              <th scope="col">Checked</th>
              <th scope="col" className="numeric">
                Balance
              </th>
            </tr>
          </thead>
          <tbody>
            {data.accounts.map((account) => (
              <tr key={account.id} className={account.closed ? 'closed' : undefined}>
                <td>
                  <Link to={`/accounts/${account.id}`}>{account.name}</Link>
                  {!account.mine && <span className="badge">Shared with you</span>}
                  {account.closed && <span className="badge">Closed</span>}
                </td>
                <td>{kindLabels[account.kind]}</td>
                <td className={checked(account.id).mismatch ? 'checked-cell mismatch' : 'checked-cell'}>
                  {account.closed ? '' : checked(account.id).text}
                </td>
                <td className="numeric amount">{formatAmount(account.balances[0]?.amount ?? '0', account.currency, data.locale)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </>
  );
}
