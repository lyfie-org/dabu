import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, type Account, type Reconciliation, type StatementCheck } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, today } from '../../dates';
import { uuidv7 } from '../../ids';
import { formatAmount, parseTypedAmount } from '../../money';
import { describeReconciliation } from './reconciliationText';

export function ReconciliationPanel({ account }: { account: Account }) {
  const { settings, locale, exponentOf } = useAppData();
  const [reconciliation, setReconciliation] = useState<Reconciliation>();
  const [failed, setFailed] = useState(false);
  const [error, setError] = useState<string>();

  const load = useCallback(() => {
    api
      .reconciliation(account.id)
      .then((loaded) => {
        setReconciliation(loaded);
        setFailed(false);
      })
      .catch(() => setFailed(true));
  }, [account]);

  useEffect(load, [load]);

  const date = (isoDate: string) => formatDate(isoDate, settings.dateFormat, locale);
  const money = (amount: string) => formatAmount(amount, account.currency, locale);

  async function addStatement(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const formElement = event.currentTarget;
    const form = new FormData(formElement);
    const typed = String(form.get('closing')).trim();
    const negative = typed.startsWith('-');
    const closing = parseTypedAmount(typed.replace(/^-/, ''), exponentOf(account.currency), locale);
    if (closing === null) {
      setError(`Enter the closing balance as an amount in ${account.currency}.`);
      return;
    }
    try {
      setReconciliation(
        await api.addStatement(account.id, { id: uuidv7(), on: String(form.get('on')), closing: `${negative ? '-' : ''}${closing}` }),
      );
      setError(undefined);
      formElement.reset();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  async function remove(statement: StatementCheck) {
    try {
      await api.removeStatement(statement.id);
      load();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  if (!reconciliation) {
    return failed ? <p className="faint">Could not load the statement check.</p> : null;
  }

  return (
    <section className="settings-section" aria-labelledby="reconciliation-heading">
      <h2 id="reconciliation-heading">Checked against statements</h2>
      <p>{describeReconciliation(reconciliation, date, money)}</p>
      {reconciliation.statements.length > 0 && (
        <div className="table-scroll">
          <table className="ledger-table">
            <thead>
              <tr>
                <th scope="col">Statement</th>
                <th scope="col" className="numeric">
                  Bank says
                </th>
                <th scope="col" className="numeric">
                  Ledger says
                </th>
                <th scope="col" className="numeric">
                  Difference
                </th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {reconciliation.statements.map((statement) => (
                <tr key={statement.id}>
                  <td>
                    {statement.from ? `${date(statement.from)} to ${date(statement.to)}` : date(statement.to)}
                    {statement.batchId === null && <span className="badge">Entered by hand</span>}
                  </td>
                  <td className="numeric amount">{money(statement.closing.amount)}</td>
                  <td className="numeric amount">{money(statement.ledger.amount)}</td>
                  <td className={`numeric amount ${statement.matches ? 'faint' : 'mismatch'}`}>
                    {statement.matches ? 'Matches' : money(statement.difference.amount)}
                  </td>
                  <td>
                    {statement.batchId === null && (
                      <button className="button button-quiet" type="button" onClick={() => remove(statement)}>
                        Remove
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {!account.closed && (
        <form className="statement-form" onSubmit={addStatement} aria-label="Add a closing balance">
          <label className="entry-field">
            <span>Statement ends on</span>
            <input name="on" type="date" defaultValue={today()} required />
          </label>
          <label className="entry-field">
            <span>Closing balance ({account.currency})</span>
            <input name="closing" inputMode="decimal" required />
          </label>
          <button className="button button-quiet" type="submit">
            Check this balance
          </button>
        </form>
      )}
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
