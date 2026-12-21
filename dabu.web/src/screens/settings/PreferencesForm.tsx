import { useState, type FormEvent } from 'react';
import { api, type DateFormat, type PersonalSettings } from '../../api';
import { useAppData } from '../../AppData';
import { SelectField } from '../../components/SelectField';
import {
  currencyOptions,
  dateFormatOptions,
  localeOptions,
  monthDayOptions,
  monthOptions,
  weekStartOptions,
} from './preferenceOptions';

type PreferencesFormProps = {
  saved: PersonalSettings;
};

function readPreferences(form: FormData): PersonalSettings {
  const text = (name: string) => String(form.get(name)) || null;
  const weekStart = text('weekStart');
  return {
    locale: text('locale'),
    baseCurrency: text('baseCurrency'),
    dateFormat: text('dateFormat') as DateFormat | null,
    weekStart: weekStart === null ? null : Number(weekStart),
    monthStartDay: Number(form.get('monthStartDay')),
    financialYearStartMonth: Number(form.get('financialYearStartMonth')),
  };
}

export function PreferencesForm({ saved }: PreferencesFormProps) {
  const [status, setStatus] = useState<string>();
  const [busy, setBusy] = useState(false);
  const { reloadSettings } = useAppData();

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setBusy(true);
    try {
      await api.saveSettings(readPreferences(new FormData(event.currentTarget)));
      await reloadSettings();
      setStatus('Saved.');
    } catch (failure) {
      setStatus(failure instanceof Error ? failure.message : String(failure));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="form settings-form" onSubmit={save} onChange={() => setStatus(undefined)}>
      <SelectField label="Language and number style" name="locale" options={localeOptions} defaultValue={saved.locale ?? ''} />
      <SelectField label="Main currency" name="baseCurrency" options={currencyOptions} defaultValue={saved.baseCurrency ?? ''} />
      <SelectField label="Date format" name="dateFormat" options={dateFormatOptions} defaultValue={saved.dateFormat ?? ''} />
      <SelectField
        label="Week starts on"
        name="weekStart"
        options={weekStartOptions}
        defaultValue={saved.weekStart === null ? '' : String(saved.weekStart)}
      />
      <SelectField
        label="Monthly budgets start on day"
        name="monthStartDay"
        options={monthDayOptions}
        defaultValue={String(saved.monthStartDay)}
      />
      <SelectField
        label="Financial year starts in"
        name="financialYearStartMonth"
        options={monthOptions}
        defaultValue={String(saved.financialYearStartMonth)}
      />
      <div className="form-actions">
        <button className="button button-primary" type="submit" disabled={busy}>
          {busy ? 'Saving' : 'Save preferences'}
        </button>
        {status && <span role="status">{status}</span>}
      </div>
    </form>
  );
}
