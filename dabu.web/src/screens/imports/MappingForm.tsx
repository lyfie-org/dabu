import { useState, type FormEvent, type MouseEvent } from 'react';
import { api, type Account, type DateOrder, type ImportProfile, type UploadedFile } from '../../api';
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Select } from '../../components/Select';
import { SelectField } from '../../components/SelectField';
import { Switch } from '../../components/Switch';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { assignRole, completeMapping, fitsColumns, roleLabels, roleOf, type ColumnRole, type MappingDraft } from './columnRoles';

const dateOrders: { value: DateOrder; label: string }[] = [
  { value: 'DayMonthYear', label: 'Day, month, year' },
  { value: 'MonthDayYear', label: 'Month, day, year' },
  { value: 'YearMonthDay', label: 'Year, month, day' },
];

type MappingFormProps = {
  file: UploadedFile;
  account: Account;
  initial: MappingDraft;
  profiles: ImportProfile[];
  password: string | null;
  onImported: (batchId: string) => void;
  onBack: () => void;
};

export function MappingForm({ file, account, initial, profiles, password, onImported, onBack }: MappingFormProps) {
  const [mapping, setMapping] = useState(initial);
  const [profileId, setProfileId] = useState('');
  const [profileName, setProfileName] = useState('');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const columns = Array.from({ length: file.columnCount }, (_, column) => column);
  const usableProfiles = profiles.filter((profile) => fitsColumns(profile.mapping, file.columnCount));

  const update = (change: Partial<MappingDraft>) => setMapping((current) => ({ ...current, ...change }));

  function chooseProfile(id: string) {
    setProfileId(id);
    const profile = profiles.find((candidate) => candidate.id === id);
    if (profile) {
      setMapping(profile.mapping);
    }
  }

  async function downloadScrambled(event: MouseEvent<HTMLAnchorElement>) {
    event.preventDefault();
    try {
      const link = document.createElement('a');
      link.href = URL.createObjectURL(await api.scrambledCopy(file.sha256, password));
      link.download = `${file.name.replace(/\.[^.]+$/, '')}-scrambled.csv`;
      link.click();
      URL.revokeObjectURL(link.href);
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const complete = completeMapping(mapping);
    if ('error' in complete) {
      setError(complete.error);
      return;
    }
    setBusy(true);
    try {
      let savedProfileId = profileId || null;
      if (profileName.trim()) {
        savedProfileId = (await api.saveImportProfile({ id: uuidv7(), name: profileName.trim(), mapping: complete.mapping })).id;
      }
      const batch = await api.createImport({
        id: uuidv7(),
        accountId: account.id,
        sha256: file.sha256,
        mapping: complete.mapping,
        profileId: savedProfileId,
        password,
      });
      onImported(batch.id);
    } catch (failure) {
      setError(failureText(failure));
      setBusy(false);
    }
  }

  return (
    <form className="card form" onSubmit={submit} aria-label="Match the columns">
      <div>
        <h2>What&rsquo;s in each column?</h2>
        <p className="lead">Dabu needs the date, the payee and the amount. The rest is optional.</p>
      </div>
      {usableProfiles.length > 0 && (
        <SelectField
          label="Use saved columns"
          value={profileId}
          onChange={chooseProfile}
          options={[{ value: '', label: 'None' }, ...usableProfiles.map((profile) => ({ value: profile.id, label: profile.name }))]}
        />
      )}

      <div className="mapping-preview">
        <table className="ledger-table">
          <thead>
            <tr>
              {columns.map((column) => (
                <th scope="col" key={column}>
                  <Select
                    label={`Column ${column + 1}`}
                    size="small"
                    value={roleOf(mapping, column)}
                    onChange={(role) => setMapping(assignRole(mapping, column, role as ColumnRole))}
                    options={(Object.keys(roleLabels) as ColumnRole[]).map((role) => ({ value: role, label: roleLabels[role] }))}
                  />
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {file.rows.map((row, index) => (
              <tr key={index} className={index < mapping.headerRows ? 'skipped' : undefined}>
                {columns.map((column) => (
                  <td key={column} className={roleOf(mapping, column) === 'ignore' ? 'faint' : undefined}>
                    {row[column] ?? ''}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <Disclosure summary="Fine-tune how it is read">
        <div className="field-pair">
          <Field
            label="Rows to skip"
            type="number"
            min={0}
            max={100}
            value={mapping.headerRows}
            onChange={(event) => update({ headerRows: Math.max(0, Number(event.target.value)) })}
            help="Headings at the top that are not transactions. Skipped rows are crossed out above."
          />
          <SelectField
            label="Dates are written"
            value={mapping.dateOrder}
            onChange={(dateOrder) => update({ dateOrder: dateOrder as DateOrder })}
            options={dateOrders}
          />
        </div>
        <Switch
          label="Decimals use a comma, like 1.234,56"
          checked={mapping.decimalComma}
          onChange={(decimalComma) => update({ decimalComma })}
        />
        <Switch
          label="Spending is shown without a minus sign"
          checked={mapping.negateAmounts}
          onChange={(negateAmounts) => update({ negateAmounts })}
        />
      </Disclosure>

      <Field
        label="Remember this layout as"
        value={profileName}
        maxLength={64}
        placeholder="Optional"
        onChange={(event) => setProfileName(event.target.value)}
      />
      <ErrorText>{error}</ErrorText>
      <div className="form-actions">
        <button className="button button-primary" type="submit" disabled={busy}>
          {busy ? 'Importing…' : 'Import'}
        </button>
        <button className="button button-quiet" type="button" onClick={onBack}>
          Back
        </button>
      </div>
      {!file.recognised && (
        <Disclosure summary="Help Dabu learn this bank">
          <p>
            Download a{' '}
            <a href={`/api/v1/files/${file.sha256}/scrambled`} download onClick={password ? downloadScrambled : undefined}>
              scrambled copy
            </a>{' '}
            to share with the project. Names and numbers are replaced, dates and headings stay. Look it over before you share it.
          </p>
        </Disclosure>
      )}
    </form>
  );
}
