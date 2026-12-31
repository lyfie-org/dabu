import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { CaretRight, Plus } from '@phosphor-icons/react';
import { api, type Account, type Holding } from '../../api';
import { useAppData } from '../../AppData';
import { DateField } from '../../components/DateField';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { Sheet } from '../../components/Sheet';
import { UndoToast } from '../../components/UndoToast';
import { formatDate, today } from '../../dates';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { formatAmount, parseTypedAmount } from '../../money';

const quantityDecimals = 8;

export function HoldingsPanel({ account }: { account: Account }) {
  const { locale, settings, reloadAccounts } = useAppData();
  const [holdings, setHoldings] = useState<Holding[]>([]);
  const [editing, setEditing] = useState<Holding | 'new' | null>(null);
  const [error, setError] = useState<string>();
  const [removed, setRemoved] = useState<Holding | null>(null);
  const dismissRemoved = useCallback(() => setRemoved(null), []);

  const load = useCallback(() => {
    api.holdings(account.id).then(setHoldings);
  }, [account.id]);

  useEffect(load, [load]);

  async function save(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const quantity = parseTypedAmount(String(values.get('quantity')), quantityDecimals, locale);
    const price = parseTypedAmount(String(values.get('price')), quantityDecimals, locale);
    if (quantity === null || price === null) {
      setError('Enter the units and the price as numbers.');
      return;
    }
    try {
      await api.saveHolding(account.id, editing === 'new' || editing === null ? uuidv7() : editing.id, {
        name: String(values.get('name')),
        quantity,
        price,
        pricedOn: String(values.get('pricedOn')),
      });
      setError(undefined);
      close();
      load();
      await reloadAccounts();
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  async function remove(holding: Holding) {
    await api.removeHolding(account.id, holding.id);
    setRemoved(holding);
    load();
    await reloadAccounts();
  }

  async function undoRemove() {
    if (removed) {
      const { name, quantity, price, pricedOn } = removed;
      await api.saveHolding(account.id, removed.id, { name, quantity, price, pricedOn });
      setRemoved(null);
      load();
      await reloadAccounts();
    }
  }

  const current = editing === 'new' ? null : editing;

  return (
    <section className="section" aria-labelledby="holdings-heading">
      <div className="section-head">
        <Title
          id="holdings-heading"
          help={<>Shares, funds or anything counted in units. Units times price is added to this account and your net worth.</>}
        >
          What you hold
        </Title>
        <button className="text-button" type="button" onClick={() => setEditing('new')}>
          <Plus size={16} />
          Add
        </button>
      </div>
      {holdings.length === 0 && <p className="empty">Add a fund or share to track its value.</p>}
      {holdings.length > 0 && (
        <ul className="rows group">
          {holdings.map((holding) => (
            <li key={holding.id}>
              <button className="row row-link" type="button" onClick={() => setEditing(holding)}>
                <span className="row-text">
                  {holding.name}
                  <small>
                    {holding.quantity} units at {holding.price}, {formatDate(holding.pricedOn, settings.dateFormat, locale)}
                  </small>
                </span>
                <span className="amount">{formatAmount(holding.value.amount, holding.value.currency, locale)}</span>
                <CaretRight className="row-arrow" size={16} aria-hidden="true" />
              </button>
            </li>
          ))}
        </ul>
      )}
      {editing !== null && (
        <Sheet
          title={current ? current.name : 'New holding'}
          onClosed={() => {
            setEditing(null);
            setError(undefined);
          }}
        >
          {(close) => (
            <form className="form" onSubmit={(event) => save(event, close)} aria-label={current ? `Update ${current.name}` : 'New holding'}>
              <Field label="Name" name="name" required maxLength={80} defaultValue={current?.name} placeholder="Index fund" />
              <div className="field-pair">
                <Field label="Units" name="quantity" inputMode="decimal" required defaultValue={current?.quantity} />
                <Field
                  label="Price per unit"
                  name="price"
                  unit={account.currency}
                  inputMode="decimal"
                  required
                  defaultValue={current?.price}
                />
              </div>
              <DateField label="Price as of" name="pricedOn" defaultValue={today()} />
              <ErrorText>{error}</ErrorText>
              <button className="button button-primary button-wide" type="submit">
                Save
              </button>
              {current && (
                <button
                  className="button button-quiet button-danger button-wide"
                  type="button"
                  onClick={() => {
                    close();
                    remove(current);
                  }}
                >
                  Remove
                </button>
              )}
            </form>
          )}
        </Sheet>
      )}
      {removed && <UndoToast message={`${removed.name} removed`} onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </section>
  );
}
