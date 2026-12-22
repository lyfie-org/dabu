import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api, type Account, type Holding } from '../../api';
import { useAppData } from '../../AppData';
import { UndoToast } from '../../components/UndoToast';
import { formatDate, today } from '../../dates';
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

  async function save(event: FormEvent<HTMLFormElement>) {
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
      setEditing(null);
      load();
      await reloadAccounts();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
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
    <section className="settings-section" aria-labelledby="holdings-heading">
      <div className="panel-row">
        <h2 id="holdings-heading">Holdings</h2>
        {editing === null && (
          <button className="button button-quiet" type="button" onClick={() => setEditing('new')}>
            Add a holding
          </button>
        )}
      </div>
      <p className="lead">Units you hold and their latest price. Their value counts towards this account in your net worth.</p>
      {holdings.length > 0 && (
        <table className="ledger-table">
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col" className="numeric">
                Units
              </th>
              <th scope="col" className="numeric">
                Price
              </th>
              <th scope="col" className="numeric">
                Value
              </th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            {holdings.map((holding) => (
              <tr key={holding.id}>
                <td>
                  {holding.name}
                  <div className="row-memo">Priced on {formatDate(holding.pricedOn, settings.dateFormat, locale)}</div>
                </td>
                <td className="numeric amount">{holding.quantity}</td>
                <td className="numeric amount">{holding.price}</td>
                <td className="numeric amount">{formatAmount(holding.value.amount, holding.value.currency, locale)}</td>
                <td className="numeric">
                  <button className="button button-quiet" type="button" onClick={() => setEditing(holding)}>
                    Update
                  </button>{' '}
                  <button className="button button-quiet" type="button" onClick={() => remove(holding)}>
                    Remove
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {editing !== null && (
        <form
          key={current?.id ?? 'new'}
          className="entry-fields"
          onSubmit={save}
          aria-label={current ? `Update ${current.name}` : 'New holding'}
        >
          <label className="entry-field entry-payee">
            <span>Name</span>
            <input name="name" required maxLength={80} defaultValue={current?.name ?? ''} />
          </label>
          <label className="entry-field entry-amount">
            <span>Units</span>
            <input name="quantity" inputMode="decimal" required defaultValue={current?.quantity ?? ''} />
          </label>
          <label className="entry-field entry-amount">
            <span>Price per unit ({account.currency})</span>
            <input name="price" inputMode="decimal" required defaultValue={current?.price ?? ''} />
          </label>
          <label className="entry-field">
            <span>Priced on</span>
            <input name="pricedOn" type="date" required defaultValue={current?.pricedOn ?? today()} />
          </label>
          <button className="button button-primary" type="submit">
            Save
          </button>
          <button className="button button-quiet" type="button" onClick={() => setEditing(null)}>
            Cancel
          </button>
        </form>
      )}
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {removed && <UndoToast message={`${removed.name} removed.`} onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </section>
  );
}
