import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, type Bill, type Cadence, type RecurringPayment, type RecurringSuggestion } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, localDate } from '../../dates';
import { uuidv7 } from '../../ids';
import { formatAmount, parseTypedAmount } from '../../money';
import { cadenceLabels, shiftMonth, statusText } from './billText';

export function BillsScreen() {
  const { accounts, settings, locale, exponentOf } = useAppData();
  const [month, setMonth] = useState(localDate(new Date()).slice(0, 7));
  const [bills, setBills] = useState<Bill[]>();
  const [items, setItems] = useState<RecurringPayment[]>([]);
  const [suggestions, setSuggestions] = useState<RecurringSuggestion[]>([]);
  const [adding, setAdding] = useState(false);
  const [error, setError] = useState<string>();
  const accountName = (id: string) => accounts.find((account) => account.id === id)?.name ?? '';
  const date = (isoDate: string) => formatDate(isoDate, settings.dateFormat, locale);
  const money = (amount: string, currency: string) => formatAmount(amount, currency, locale);

  const load = useCallback(() => {
    Promise.all([api.bills(month), api.recurring()])
      .then(([monthBills, page]) => {
        setBills(monthBills);
        setItems(page.items);
        setSuggestions(page.suggestions);
      })
      .catch((failure: unknown) => setError(failure instanceof Error ? failure.message : String(failure)));
  }, [month]);

  useEffect(load, [load]);

  async function attempt(action: () => Promise<unknown>) {
    try {
      await action();
      setError(undefined);
      load();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  function track(suggestion: RecurringSuggestion) {
    return attempt(() =>
      api.saveRecurring(uuidv7(), {
        accountId: suggestion.accountId,
        name: suggestion.name,
        payeeKey: suggestion.payeeKey,
        categoryId: null,
        amount: suggestion.amount.amount,
        cadence: suggestion.cadence,
        firstDue: suggestion.nextDue,
        tolerancePercent: suggestion.tolerancePercent,
      }),
    );
  }

  function expectAmount(item: RecurringPayment, amount: string) {
    return attempt(() =>
      api.saveRecurring(item.id, {
        accountId: item.accountId,
        name: item.name,
        payeeKey: item.payeeKey,
        categoryId: item.categoryId,
        amount,
        cadence: item.cadence,
        firstDue: item.firstDue,
        tolerancePercent: item.tolerancePercent,
      }),
    );
  }

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const accountId = String(form.get('accountId'));
    const currency = accounts.find((account) => account.id === accountId)?.currency ?? 'INR';
    const typed = parseTypedAmount(String(form.get('amount')).replace(/^-/, ''), exponentOf(currency), locale);
    if (typed === null) {
      setError(`Enter the amount in ${currency}.`);
      return;
    }
    const incoming = form.get('direction') === 'in';
    await attempt(async () => {
      await api.saveRecurring(uuidv7(), {
        accountId,
        name: String(form.get('name')).trim(),
        payeeKey: null,
        categoryId: null,
        amount: incoming ? typed : `-${typed}`,
        cadence: String(form.get('cadence')) as Cadence,
        firstDue: String(form.get('firstDue')),
        tolerancePercent: Number(form.get('tolerance')),
      });
      setAdding(false);
    });
  }

  return (
    <>
      <div className="panel-row">
        <h1>Bills</h1>
        {!adding && (
          <button className="button button-primary" type="button" onClick={() => setAdding(true)}>
            Add a recurring payment
          </button>
        )}
      </div>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {adding && (
        <form className="settings-section form settings-form" onSubmit={add} aria-label="New recurring payment">
          <label className="entry-field">
            <span>Payee, as it appears on statements</span>
            <input name="name" required maxLength={120} />
          </label>
          <label className="entry-field">
            <span>Account</span>
            <select name="accountId">
              {accounts
                .filter((account) => !account.closed)
                .map((account) => (
                  <option key={account.id} value={account.id}>
                    {account.name}
                  </option>
                ))}
            </select>
          </label>
          <label className="entry-field">
            <span>Amount</span>
            <input name="amount" required inputMode="decimal" />
          </label>
          <label className="entry-field">
            <span>Money</span>
            <select name="direction" defaultValue="out">
              <option value="out">Going out</option>
              <option value="in">Coming in</option>
            </select>
          </label>
          <label className="entry-field">
            <span>Repeats</span>
            <select name="cadence" defaultValue="Monthly">
              {(Object.keys(cadenceLabels) as Cadence[]).map((cadence) => (
                <option key={cadence} value={cadence}>
                  {cadenceLabels[cadence]}
                </option>
              ))}
            </select>
          </label>
          <label className="entry-field">
            <span>Next due on</span>
            <input name="firstDue" type="date" required defaultValue={localDate(new Date())} />
          </label>
          <label className="entry-field">
            <span>Amount may vary by (%)</span>
            <input name="tolerance" type="number" min={0} max={100} defaultValue={0} />
          </label>
          <div className="form-actions">
            <button className="button button-primary" type="submit">
              Add
            </button>
            <button className="button button-quiet" type="button" onClick={() => setAdding(false)}>
              Cancel
            </button>
          </div>
        </form>
      )}

      <section className="settings-section" aria-labelledby="month-heading">
        <div className="panel-row">
          <h2 id="month-heading">
            {new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric', timeZone: 'UTC' }).format(new Date(`${month}-01T00:00:00Z`))}
          </h2>
          <div className="form-actions">
            <button className="button button-quiet" type="button" onClick={() => setMonth(shiftMonth(month, -1))}>
              Previous month
            </button>
            <button className="button button-quiet" type="button" onClick={() => setMonth(shiftMonth(month, 1))}>
              Next month
            </button>
          </div>
        </div>
        {bills && bills.length === 0 && <p className="faint">Nothing due this month.</p>}
        {bills && bills.length > 0 && (
          <ul className="bill-list">
            {bills.map((bill) => (
              <li key={`${bill.itemId}-${bill.dueOn}`} className={`bill bill-${bill.status.toLowerCase()}`}>
                <span className="bill-date">{date(bill.dueOn)}</span>
                <span>
                  <strong>{bill.name}</strong>
                  <span className="faint"> · {accountName(bill.accountId)}</span>
                </span>
                <span className="numeric amount">{money(bill.expected.amount, bill.expected.currency)}</span>
                <span className="bill-status">{statusText(bill, (amount) => money(amount, bill.expected.currency), date)}</span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="settings-section" aria-labelledby="recurring-heading">
        <h2 id="recurring-heading">Recurring payments</h2>
        {items.length === 0 && <p className="faint">None yet. Track one Dabu found below, or add one.</p>}
        <ul className="rule-list">
          {items.map((item) => {
            const lastPaid = item.last?.paid;
            return (
              <li key={item.id}>
                <div>
                  <strong>{item.name}</strong>
                  <p className="faint">
                    {money(item.amount.amount, item.amount.currency)} {cadenceLabels[item.cadence]} from {accountName(item.accountId)}.
                    {item.next && ` Next due ${date(item.next.dueOn)}.`}
                    {item.last?.priceChanged && lastPaid && ` The last charge was ${money(lastPaid.amount.amount, item.amount.currency)}.`}
                  </p>
                </div>
                <div className="form-actions">
                  {item.last?.priceChanged && lastPaid && (
                    <button className="button button-quiet" type="button" onClick={() => expectAmount(item, lastPaid.amount.amount)}>
                      Expect {money(lastPaid.amount.amount, item.amount.currency)} from now on
                    </button>
                  )}
                  <button className="button button-quiet" type="button" onClick={() => attempt(() => api.removeRecurring(item.id))}>
                    Stop tracking
                  </button>
                </div>
              </li>
            );
          })}
        </ul>
      </section>

      {suggestions.length > 0 && (
        <section className="settings-section" aria-labelledby="suggestions-heading">
          <h2 id="suggestions-heading">These look recurring</h2>
          <ul className="rule-list">
            {suggestions.map((suggestion) => (
              <li key={`${suggestion.accountId}-${suggestion.payeeKey}`}>
                <div>
                  <strong>{suggestion.name}</strong>
                  <p className="faint">
                    {money(suggestion.amount.amount, suggestion.amount.currency)} {cadenceLabels[suggestion.cadence]} from{' '}
                    {accountName(suggestion.accountId)}, seen {suggestion.seen} times; next around {date(suggestion.nextDue)}.
                  </p>
                </div>
                <div className="form-actions">
                  <button className="button button-quiet" type="button" onClick={() => track(suggestion)}>
                    Track it
                  </button>
                  <button
                    className="button button-quiet"
                    type="button"
                    onClick={() => attempt(() => api.dismissRecurring(suggestion.accountId, suggestion.payeeKey))}
                  >
                    Not recurring
                  </button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}
    </>
  );
}
