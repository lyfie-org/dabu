import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CheckCircle, Plus, Trash } from '@phosphor-icons/react';
import { api, type Account, type Reconciliation, type StatementCheck } from '../../api';
import { useAppData } from '../../AppData';
import { DateField } from '../../components/DateField';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { Sheet } from '../../components/Sheet';
import { formatDate, today } from '../../dates';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { formatAmount, parseTypedAmount } from '../../money';
import { describeReconciliation } from './reconciliationText';

export function ReconciliationPanel({ account }: { account: Account }) {
  const { settings, locale, exponentOf } = useAppData();
  const [reconciliation, setReconciliation] = useState<Reconciliation>();
  const [failed, setFailed] = useState(false);
  const [adding, setAdding] = useState(false);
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

  async function addStatement(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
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
      close();
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  async function remove(statement: StatementCheck) {
    try {
      await api.removeStatement(statement.id);
      load();
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  if (!reconciliation) {
    return failed ? <p className="faint">This couldn&rsquo;t be loaded.</p> : null;
  }

  return (
    <section className="section" aria-labelledby="reconciliation-heading">
      <div className="section-head">
        <Title
          id="reconciliation-heading"
          help={<>Dabu compares your bank&rsquo;s closing balance with yours. If they match, nothing is missing or counted twice.</>}
        >
          Balance check
        </Title>
        {!account.closed && (
          <button className="text-button" type="button" onClick={() => setAdding(true)}>
            <Plus size={16} />
            Add
          </button>
        )}
      </div>
      <p className={reconciliation.latest?.matches ? 'all-clear' : 'empty'}>
        {reconciliation.latest?.matches && <CheckCircle size={22} weight="duotone" />}
        {describeReconciliation(reconciliation, date, money)}
      </p>
      {reconciliation.statements.length > 0 && (
        <ul className="rows group">
          {reconciliation.statements.map((statement) => (
            <li key={statement.id} className="row">
              <span className="row-text">
                {statement.from ? `${date(statement.from)} to ${date(statement.to)}` : date(statement.to)}
                <small className={statement.matches ? undefined : 'mismatch'}>
                  {statement.matches ? 'Matches' : `Off by ${money(statement.difference.amount)}`}
                </small>
              </span>
              <span className="amount">{money(statement.closing.amount)}</span>
              {statement.batchId === null && (
                <button className="icon-button" type="button" aria-label={`Remove ${date(statement.to)}`} onClick={() => remove(statement)}>
                  <Trash size={18} />
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {!adding && <ErrorText>{error}</ErrorText>}
      {adding && (
        <Sheet
          title="Check a balance"
          onClosed={() => {
            setAdding(false);
            setError(undefined);
          }}
        >
          {(close) => (
            <form className="form" onSubmit={(event) => addStatement(event, close)} aria-label="Check a balance">
              <Field label="Closing balance" name="closing" unit={account.currency} inputMode="decimal" required autoComplete="off" />
              <DateField label="Statement ends on" name="on" defaultValue={today()} />
              <ErrorText>{error}</ErrorText>
              <button className="button button-primary button-wide" type="submit">
                Check
              </button>
            </form>
          )}
        </Sheet>
      )}
    </section>
  );
}
