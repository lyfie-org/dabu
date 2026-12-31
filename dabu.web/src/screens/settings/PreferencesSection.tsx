import { useId, useState } from 'react';
import { api, type DateFormat, type PersonalSettings } from '../../api';
import { useAppData } from '../../AppData';
import { currencyOptions } from '../../currencyOptions';
import { ErrorText } from '../../components/ErrorText';
import { HelpTip } from '../../components/HelpTip';
import type { Option } from '../../components/options';
import { Select } from '../../components/Select';
import { failureText } from '../../failure';
import { dateFormatOptions, localeOptions, monthDayOptions, monthOptions, weekStartOptions } from './preferenceOptions';

export function PreferencesSection() {
  const { settings, currencies, reloadSettings } = useAppData();
  const [chosen, setChosen] = useState(settings);
  const [error, setError] = useState<string>();

  async function change(part: Partial<PersonalSettings>) {
    const next = { ...chosen, ...part };
    setChosen(next);
    try {
      await api.saveSettings(next);
      setError(undefined);
      await reloadSettings();
    } catch (failure) {
      setChosen(settings);
      setError(failureText(failure));
    }
  }

  return (
    <section className="section" aria-labelledby="preferences-heading">
      <h2 id="preferences-heading" className="section-title">
        Preferences
      </h2>
      <div className="rows group">
        <Preference
          label="Main currency"
          help="Your totals and net worth are shown in this currency."
          options={[{ value: '', label: 'Not chosen' }, ...currencyOptions(currencies)]}
          value={chosen.baseCurrency ?? ''}
          onChange={(value) => change({ baseCurrency: value || null })}
        />
        <Preference
          label="Number style"
          help="How amounts and dates are written, like ₹1,00,000 or ₹100,000."
          options={localeOptions}
          value={chosen.locale ?? ''}
          onChange={(value) => change({ locale: value || null })}
        />
        <Preference
          label="Date format"
          options={dateFormatOptions}
          value={chosen.dateFormat ?? ''}
          onChange={(value) => change({ dateFormat: (value || null) as DateFormat | null })}
        />
        <Preference
          label="Week starts on"
          options={weekStartOptions}
          value={chosen.weekStart === null ? '' : String(chosen.weekStart)}
          onChange={(value) => change({ weekStart: value === '' ? null : Number(value) })}
        />
        <Preference
          label="Month starts on day"
          help="Set this to your payday to see each month from one salary to the next."
          options={monthDayOptions}
          value={String(chosen.monthStartDay)}
          onChange={(value) => change({ monthStartDay: Number(value) })}
        />
        <Preference
          label="Financial year starts in"
          options={monthOptions}
          value={String(chosen.financialYearStartMonth)}
          onChange={(value) => change({ financialYearStartMonth: Number(value) })}
        />
      </div>
      <ErrorText>{error}</ErrorText>
    </section>
  );
}

type PreferenceProps = {
  label: string;
  help?: string;
  options: Option[];
  value: string;
  onChange: (value: string) => void;
};

function Preference({ label, help, options, value, onChange }: PreferenceProps) {
  const id = useId();

  return (
    <div className="row">
      <span className="row-text row-label">
        <label htmlFor={id}>{label}</label>
        {help && <HelpTip about={label}>{help}</HelpTip>}
      </span>
      <Select id={id} label={label} size="small" options={options} value={value} onChange={onChange} />
    </div>
  );
}
