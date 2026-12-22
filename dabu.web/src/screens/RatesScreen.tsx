import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router';
import { api, type Rate, type RateList } from '../api';
import { useAppData } from '../AppData';
import { UndoToast } from '../components/UndoToast';
import { formatDate, today } from '../dates';
import { formatRate, parseTypedAmount } from '../money';

const rateDecimals = 10;

export function RatesScreen() {
  const { settings, locale } = useAppData();
  const [searchParams] = useSearchParams();
  const [to, setTo] = useState<string | null>(searchParams.get('to'));
  const [list, setList] = useState<RateList>();
  const [error, setError] = useState<string>();
  const [removed, setRemoved] = useState<Rate | null>(null);
  const dismissRemoved = useCallback(() => setRemoved(null), []);

  const load = useCallback(() => {
    api.rates(to).then(setList);
  }, [to]);

  useEffect(load, [load]);

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const values = new FormData(form);
    const rate = parseTypedAmount(String(values.get('rate')), rateDecimals, locale);
    if (!list || rate === null) {
      setError('Enter the rate as a positive number.');
      return;
    }
    try {
      await api.saveRate({ base: String(values.get('base')), quote: list.to, on: String(values.get('on')), rate });
      setError(undefined);
      form.reset();
      load();
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
    }
  }

  async function remove(rate: Rate) {
    await api.removeRate(rate);
    setRemoved(rate);
    load();
  }

  async function undoRemove() {
    if (removed) {
      await api.saveRate(removed);
      setRemoved(null);
      load();
    }
  }

  if (!list) {
    return null;
  }

  const missing = list.currencies.filter((item) => item.rate === null).map((item) => item.currency);

  return (
    <>
      <h1>Exchange rates</h1>
      <p className="lead">
        Dabu fetches the European Central Bank&rsquo;s reference rates once a day. They cover about 30 currencies; add your own rate for any
        other, or to use the rate your bank gave you.
      </p>

      <section className="settings-section" aria-labelledby="current-rates">
        <div className="panel-row">
          <h2 id="current-rates">Rates to {list.to}</h2>
          <label className="entry-field">
            <span>Compare with</span>
            <select value={list.to} onChange={(event) => setTo(event.target.value)}>
              {[...new Set([list.to, settings.baseCurrency, ...list.currencies.map((item) => item.currency)])]
                .filter((code): code is string => !!code)
                .map((code) => (
                  <option key={code} value={code}>
                    {code}
                  </option>
                ))}
            </select>
          </label>
        </div>
        {list.currencies.length === 0 ? (
          <p>All your accounts are in {list.to}, so no rate is needed.</p>
        ) : (
          <table className="ledger-table">
            <tbody>
              {list.currencies.map((item) => (
                <tr key={item.currency}>
                  <td>1 {item.currency}</td>
                  <td className="numeric amount">
                    {item.rate ? `${formatRate(item.rate.rate, locale)} ${list.to}` : <span className="faint">Rate unavailable</span>}
                  </td>
                  <td>
                    {item.rate &&
                      `${item.rate.source === 'manual' ? 'Yours' : 'ECB'}, ${formatDate(item.rate.on, settings.dateFormat, locale)}`}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <form className="settings-section form settings-form" onSubmit={save} aria-label="Add a rate">
        <h2>Add a rate</h2>
        <label className="entry-field">
          <span>1 unit of</span>
          <input name="base" required pattern="[A-Z]{3}" maxLength={3} defaultValue={missing[0] ?? ''} />
        </label>
        <label className="entry-field">
          <span>Is worth, in {list.to}</span>
          <input name="rate" inputMode="decimal" required />
        </label>
        <label className="entry-field">
          <span>On</span>
          <input name="on" type="date" required defaultValue={today()} />
        </label>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        <div className="form-actions">
          <button className="button button-primary" type="submit">
            Save rate
          </button>
        </div>
      </form>

      {list.manual.length > 0 && (
        <section className="settings-section" aria-labelledby="your-rates">
          <h2 id="your-rates">Rates you added</h2>
          <ul className="session-list">
            {list.manual.map((rate) => (
              <li key={`${rate.base}-${rate.quote}-${rate.on}`}>
                <span>
                  1 {rate.base} = {formatRate(rate.rate, locale)} {rate.quote} on {formatDate(rate.on, settings.dateFormat, locale)}
                </span>
                <button className="button button-quiet" type="button" onClick={() => remove(rate)}>
                  Remove
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}

      {removed && <UndoToast message="Rate removed." onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </>
  );
}
