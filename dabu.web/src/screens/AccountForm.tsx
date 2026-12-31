import { useState, type FormEvent } from 'react';
import { accountKinds, isOwed, openingAmount } from '../accountKinds';
import { api, type AccountKind } from '../api';
import { useAppData } from '../AppData';
import { DateField } from '../components/DateField';
import { currencyOptions } from '../currencyOptions';
import { ErrorText } from '../components/ErrorText';
import { Field } from '../components/Field';
import { SelectField } from '../components/SelectField';
import { today } from '../dates';
import { failureText } from '../failure';
import { uuidv7 } from '../ids';
import { localCurrency } from '../localCurrency';
import { parseTypedAmount } from '../money';

type AccountFormProps = {
  submitLabel: string;
  onAdded?: () => void;
};

const nameExamples: Record<AccountKind, string> = {
  bank: 'Everyday savings',
  card: 'Travel card',
  cash: 'Wallet',
  investment: 'Mutual funds',
  loan: 'Home loan',
  asset: 'Apartment',
};

export function AccountForm({ submitLabel, onAdded }: AccountFormProps) {
  const { settings, currencies, locale, exponentOf, reloadAccounts, reloadSettings } = useAppData();
  const [kind, setKind] = useState<AccountKind>('bank');
  const [currency, setCurrency] = useState(settings.baseCurrency ?? localCurrency(navigator.language));
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const typed = String(form.get('balance')).trim();
    const amount = typed === '' ? null : parseTypedAmount(typed.replace(/^-/, ''), exponentOf(currency), locale);
    if (typed !== '' && amount === null) {
      setError(`Enter the balance as an amount in ${currency}.`);
      return;
    }
    setBusy(true);
    try {
      await api.createAccount({
        id: uuidv7(),
        name: String(form.get('name')),
        kind,
        currency,
        openingBalance: amount === null ? null : openingAmount(`${typed.startsWith('-') ? '-' : ''}${amount}`, kind),
        openingOn: String(form.get('openingOn')),
      });
      if (settings.baseCurrency === null) {
        await api.saveSettings({ ...settings, baseCurrency: currency });
        await reloadSettings();
      }
      onAdded?.();
      await reloadAccounts();
    } catch (failure) {
      setError(failureText(failure));
      setBusy(false);
    }
  }

  return (
    <form className="form" onSubmit={add} aria-label="New account">
      <div className="kind-picker" role="group" aria-label="Type of account">
        {accountKinds.map(({ kind: choice, label, icon: Icon }) => (
          <button key={choice} type="button" aria-pressed={choice === kind} onClick={() => setKind(choice)}>
            <Icon size={24} weight={choice === kind ? 'duotone' : 'regular'} aria-hidden="true" />
            {label}
          </button>
        ))}
      </div>
      <Field label="Name" name="name" required maxLength={64} placeholder={nameExamples[kind]} autoComplete="off" />
      <div className="field-pair">
        <Field
          label={isOwed(kind) ? 'What you owe' : 'Balance'}
          name="balance"
          inputMode="decimal"
          placeholder="0"
          unit={currency}
          autoComplete="off"
        />
        <DateField
          label="As of"
          name="openingOn"
          defaultValue={today()}
          help="Today works if you are starting fresh. To import older statements, pick the day before the first one and enter the balance from then."
        />
      </div>
      <SelectField label="Currency" options={currencyOptions(currencies)} value={currency} onChange={setCurrency} />
      <ErrorText>{error}</ErrorText>
      <button className="button button-primary button-wide" type="submit" disabled={busy}>
        {busy ? 'Adding…' : submitLabel}
      </button>
    </form>
  );
}
