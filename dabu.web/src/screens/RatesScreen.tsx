import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router';
import { Plus, Trash } from '@phosphor-icons/react';
import { api, type Rate, type RateList } from '../api';
import { useAppData } from '../AppData';
import { currencyOptions } from '../currencyOptions';
import { DateField } from '../components/DateField';
import { ErrorText } from '../components/ErrorText';
import { Field } from '../components/Field';
import { Title } from '../components/Title';
import { Select } from '../components/Select';
import { SelectField } from '../components/SelectField';
import { Sheet } from '../components/Sheet';
import { UndoToast } from '../components/UndoToast';
import { formatDate, today } from '../dates';
import { failureText } from '../failure';
import { formatRate, parseTypedAmount } from '../money';

const rateDecimals = 10;

export function RatesScreen() {
  const { currencies, settings, locale } = useAppData();
  const [searchParams] = useSearchParams();
  const [to, setTo] = useState<string | null>(searchParams.get('to'));
  const [list, setList] = useState<RateList>();
  const [adding, setAdding] = useState(false);
  const [error, setError] = useState<string>();
  const [removed, setRemoved] = useState<Rate | null>(null);
  const dismissRemoved = useCallback(() => setRemoved(null), []);

  const load = useCallback(() => {
    api.rates(to).then(setList);
  }, [to]);

  useEffect(load, [load]);

  async function save(event: FormEvent<HTMLFormElement>, close: () => void) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const rate = parseTypedAmount(String(values.get('rate')), rateDecimals, locale);
    if (!list || rate === null) {
      setError('Enter the rate as a positive number.');
      return;
    }
    try {
      await api.saveRate({ base: String(values.get('base')), quote: list.to, on: String(values.get('on')), rate });
      setError(undefined);
      close();
      load();
    } catch (failure) {
      setError(failureText(failure));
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

  const choices = [...new Set([list.to, settings.baseCurrency, ...list.currencies.map((item) => item.currency)])].filter(
    (code): code is string => !!code,
  );

  return (
    <>
      <div className="page-head">
        <Title
          level={1}
          help={
            <>
              Updated daily from the European Central Bank. If a currency is missing, or your bank gave you a different rate, add your own.
            </>
          }
        >
          Exchange rates
        </Title>
        <button className="button button-primary" type="button" onClick={() => setAdding(true)}>
          <Plus size={18} />
          Add rate
        </button>
      </div>

      <section className="section" aria-labelledby="current-rates">
        <div className="section-head">
          <h2 id="current-rates" className="section-title">
            In {list.to}
          </h2>
          {choices.length > 1 && (
            <Select
              label="Show rates in"
              size="small"
              options={choices.map((code) => ({ value: code, label: code }))}
              value={list.to}
              onChange={setTo}
            />
          )}
        </div>
        {list.currencies.length === 0 ? (
          <p className="empty">All your accounts are in {list.to}, so there is nothing to convert.</p>
        ) : (
          <ul className="rows group">
            {list.currencies.map((item) => (
              <li key={item.currency} className="row">
                <span className="row-text">
                  1 {item.currency}
                  {item.rate && (
                    <small>
                      {item.rate.source === 'manual' ? 'Your rate' : 'Central bank'},{' '}
                      {formatDate(item.rate.on, settings.dateFormat, locale)}
                    </small>
                  )}
                </span>
                {item.rate ? (
                  <span className="amount">
                    {formatRate(item.rate.rate, locale)} {list.to}
                  </span>
                ) : (
                  <button className="button button-quiet" type="button" onClick={() => setAdding(true)}>
                    Add rate
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>

      {list.manual.length > 0 && (
        <section className="section" aria-labelledby="your-rates">
          <h2 id="your-rates" className="section-title">
            Added by you
          </h2>
          <ul className="rows group">
            {list.manual.map((rate) => (
              <li key={`${rate.base}-${rate.quote}-${rate.on}`} className="row">
                <span className="row-text">
                  1 {rate.base} = {formatRate(rate.rate, locale)} {rate.quote}
                  <small>{formatDate(rate.on, settings.dateFormat, locale)}</small>
                </span>
                <button className="icon-button" type="button" aria-label={`Remove ${rate.base} rate`} onClick={() => remove(rate)}>
                  <Trash size={18} />
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}

      {adding && (
        <Sheet
          title="New rate"
          onClosed={() => {
            setAdding(false);
            setError(undefined);
          }}
        >
          {(close) => (
            <form className="form" onSubmit={(event) => save(event, close)} aria-label="New rate">
              <SelectField
                label="One"
                name="base"
                defaultValue={missing[0] ?? list.currencies[0]?.currency}
                options={currencyOptions(currencies.filter((currency) => currency.code !== list.to))}
              />
              <Field label="Is worth" name="rate" unit={list.to} inputMode="decimal" required autoComplete="off" />
              <DateField label="On" name="on" defaultValue={today()} />
              <ErrorText>{error}</ErrorText>
              <button className="button button-primary button-wide" type="submit">
                Save
              </button>
            </form>
          )}
        </Sheet>
      )}

      {removed && <UndoToast message="Rate removed" onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </>
  );
}
