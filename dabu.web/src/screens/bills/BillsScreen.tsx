import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CaretLeft, CaretRight, Plus, Trash, X } from '@phosphor-icons/react';
import { api, type Bill, type Cadence, type RecurringPayment, type RecurringSuggestion } from '../../api';
import { useAppData } from '../../AppData';
import { describeDay } from '../../calendar';
import { DateField } from '../../components/DateField';
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { Segmented } from '../../components/Segmented';
import { SelectField } from '../../components/SelectField';
import { Sheet } from '../../components/Sheet';
import { formatDate, localDate } from '../../dates';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { formatAmount, parseTypedAmount } from '../../money';
import type { Direction } from '../ledger/entryDraft';
import { cadenceLabels, cadenceNames, shiftMonth, statusText } from './billText';

export function BillsScreen() {
  const { accounts, settings, locale, exponentOf } = useAppData();
  const [month, setMonth] = useState(localDate(new Date()).slice(0, 7));
  const [bills, setBills] = useState<Bill[]>();
  const [items, setItems] = useState<RecurringPayment[]>([]);
  const [suggestions, setSuggestions] = useState<RecurringSuggestion[]>([]);
  const [adding, setAdding] = useState(false);
  const [direction, setDirection] = useState<Direction>('out');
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
      .catch((failure: unknown) => setError(failureText(failure)));
  }, [month]);

  useEffect(load, [load]);

  async function attempt(action: () => Promise<unknown>) {
    try {
      await action();
      setError(undefined);
      load();
    } catch (failure) {
      setError(failureText(failure));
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

  async function add(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const accountId = String(form.get('accountId'));
    const currency = accounts.find((account) => account.id === accountId)?.currency ?? 'INR';
    const typed = parseTypedAmount(String(form.get('amount')).replace(/^-/, ''), exponentOf(currency), locale);
    if (typed === null) {
      setError(`Enter the amount in ${currency}.`);
      return;
    }
    await attempt(async () => {
      await api.saveRecurring(uuidv7(), {
        accountId,
        name: String(form.get('name')).trim(),
        payeeKey: null,
        categoryId: null,
        amount: direction === 'in' ? typed : `-${typed}`,
        cadence: String(form.get('cadence')) as Cadence,
        firstDue: String(form.get('firstDue')),
        tolerancePercent: Number(form.get('tolerance')) || 0,
      });
      close();
    });
  }

  return (
    <>
      <div className="page-head">
        <h1>Bills</h1>
        <button className="button button-primary" type="button" onClick={() => setAdding(true)}>
          <Plus size={18} />
          Add bill
        </button>
      </div>
      {!adding && <ErrorText>{error}</ErrorText>}

      {suggestions.length > 0 && (
        <section className="section" aria-labelledby="suggestions-heading">
          <Title
            id="suggestions-heading"
            help={<>Dabu noticed these payments repeat. Track one and it will tell you when it is due, missed or costs more than usual.</>}
          >
            Are these bills?
          </Title>
          <ul className="rows group">
            {suggestions.map((suggestion) => (
              <li key={`${suggestion.accountId}-${suggestion.payeeKey}`} className="row">
                <span className="row-text">
                  {suggestion.name}
                  <small>
                    {money(suggestion.amount.amount.replace('-', ''), suggestion.amount.currency)} {cadenceLabels[suggestion.cadence]}
                  </small>
                </span>
                <span className="row-actions">
                  <button className="button button-quiet" type="button" onClick={() => track(suggestion)}>
                    Track
                  </button>
                  <button
                    className="icon-button"
                    type="button"
                    aria-label={`${suggestion.name} is not a bill`}
                    title="Not a bill"
                    onClick={() => attempt(() => api.dismissRecurring(suggestion.accountId, suggestion.payeeKey))}
                  >
                    <X size={18} />
                  </button>
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}

      {items.length === 0 && suggestions.length === 0 && bills && (
        <p className="empty">Add your rent, phone or subscriptions, and Dabu will watch for them.</p>
      )}

      {items.length > 0 && (
        <>
          <section className="section" aria-labelledby="month-heading">
            <div className="section-head">
              <h2 id="month-heading" className="section-title">
                {describeDay(`${month}-01`, locale, { month: 'long', year: 'numeric' })}
              </h2>
              <span className="row-actions">
                <button className="icon-button" type="button" aria-label="Previous month" onClick={() => setMonth(shiftMonth(month, -1))}>
                  <CaretLeft size={18} />
                </button>
                <button className="icon-button" type="button" aria-label="Next month" onClick={() => setMonth(shiftMonth(month, 1))}>
                  <CaretRight size={18} />
                </button>
              </span>
            </div>
            {bills && bills.length === 0 && <p className="empty">Nothing due this month.</p>}
            {bills && bills.length > 0 && (
              <ul className="rows group">
                {bills.map((bill) => (
                  <li key={`${bill.itemId}-${bill.dueOn}`} className="row">
                    <span className={`status-dot status-${bill.status.toLowerCase()}`} aria-hidden="true" />
                    <span className="row-text">
                      {bill.name}
                      <small>{statusText(bill, (amount) => money(amount, bill.expected.currency), date)}</small>
                    </span>
                    <span className="amount">{money(bill.expected.amount, bill.expected.currency)}</span>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <section className="section" aria-labelledby="recurring-heading">
            <h2 id="recurring-heading" className="section-title">
              Tracked
            </h2>
            <ul className="rows group">
              {items.map((item) => {
                const lastPaid = item.last?.priceChanged ? item.last.paid : null;
                return (
                  <li key={item.id} className="row row-wrap">
                    <span className="row-text">
                      {item.name}
                      <small>
                        {money(item.amount.amount.replace('-', ''), item.amount.currency)} {cadenceLabels[item.cadence]} ·{' '}
                        {accountName(item.accountId)}
                      </small>
                    </span>
                    <span className="row-actions">
                      {lastPaid && (
                        <button className="button button-quiet" type="button" onClick={() => expectAmount(item, lastPaid.amount.amount)}>
                          Update to {money(lastPaid.amount.amount.replace('-', ''), item.amount.currency)}
                        </button>
                      )}
                      <button
                        className="icon-button"
                        type="button"
                        aria-label={`Stop tracking ${item.name}`}
                        title="Stop tracking"
                        onClick={() => attempt(() => api.removeRecurring(item.id))}
                      >
                        <Trash size={18} />
                      </button>
                    </span>
                  </li>
                );
              })}
            </ul>
          </section>
        </>
      )}

      {adding && (
        <Sheet
          title="New bill"
          onClosed={() => {
            setAdding(false);
            setError(undefined);
          }}
        >
          {(close) => (
            <form className="form" onSubmit={(event) => add(event, close)} aria-label="New bill">
              <Segmented
                label="Money out or in"
                value={direction}
                options={[
                  { value: 'out', label: 'I pay' },
                  { value: 'in', label: 'I receive' },
                ]}
                onChange={setDirection}
              />
              <Field
                label="Name"
                name="name"
                required
                maxLength={120}
                placeholder="Netflix"
                autoComplete="off"
                help="Use the name your bank shows, so Dabu can spot the payment when it arrives."
              />
              <Field label="Amount" name="amount" required inputMode="decimal" placeholder="0" autoComplete="off" />
              <div className="field-pair">
                <SelectField
                  label="Repeats"
                  name="cadence"
                  defaultValue="Monthly"
                  options={(Object.keys(cadenceLabels) as Cadence[]).map((cadence) => ({ value: cadence, label: cadenceNames[cadence] }))}
                />
                <DateField label="Next due" name="firstDue" defaultValue={localDate(new Date())} />
              </div>
              <SelectField
                label={direction === 'out' ? 'Paid from' : 'Paid into'}
                name="accountId"
                options={accounts.filter((account) => !account.closed).map((account) => ({ value: account.id, label: account.name }))}
              />
              <Disclosure summary="The amount changes each time">
                <Field
                  label="By up to"
                  name="tolerance"
                  type="number"
                  min={0}
                  max={100}
                  defaultValue={0}
                  unit="%"
                  help="For bills like electricity. Dabu still recognises a payment that differs by this much."
                />
              </Disclosure>
              <ErrorText>{error}</ErrorText>
              <button className="button button-primary button-wide" type="submit">
                Add bill
              </button>
            </form>
          )}
        </Sheet>
      )}
    </>
  );
}
