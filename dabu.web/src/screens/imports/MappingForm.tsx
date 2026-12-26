import { useState, type FormEvent, type MouseEvent } from 'react';
import { api, type Account, type DateOrder, type ImportProfile, type UploadedFile } from '../../api';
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
      setError(failure instanceof Error ? failure.message : String(failure));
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
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <form className="settings-section form" onSubmit={submit} aria-label="Match the columns">
      <h2>
        {file.name} into {account.name}
      </h2>
      <p className="lead">
        Tell Dabu what each column holds. Amounts are in {account.currency}. {file.rowCount} rows in the file
        {file.rows.length < file.rowCount ? `; the first ${file.rows.length} are shown` : ''}.
      </p>
      {!file.recognised && (
        <p className="faint">
          Dabu does not know this layout yet. To help add it, share a{' '}
          <a href={`/api/v1/files/${file.sha256}/scrambled`} download onClick={password ? downloadScrambled : undefined}>
            scrambled copy
          </a>
          : names and numbers are replaced with random ones, while dates and column names stay. Look through it before you share it.
        </p>
      )}
      <div className="mapping-options">
        {usableProfiles.length > 0 && (
          <label className="entry-field">
            <span>Saved columns</span>
            <select value={profileId} onChange={(event) => chooseProfile(event.target.value)}>
              <option value="">None</option>
              {usableProfiles.map((profile) => (
                <option key={profile.id} value={profile.id}>
                  {profile.name}
                </option>
              ))}
            </select>
          </label>
        )}
        <label className="entry-field">
          <span>Rows to skip at the top</span>
          <input
            type="number"
            min={0}
            max={100}
            value={mapping.headerRows}
            onChange={(event) => update({ headerRows: Math.max(0, Number(event.target.value)) })}
          />
        </label>
        <label className="entry-field">
          <span>Dates are written</span>
          <select value={mapping.dateOrder} onChange={(event) => update({ dateOrder: event.target.value as DateOrder })}>
            {dateOrders.map((order) => (
              <option key={order.value} value={order.value}>
                {order.label}
              </option>
            ))}
          </select>
        </label>
        <label className="check-field">
          <input type="checkbox" checked={mapping.decimalComma} onChange={(event) => update({ decimalComma: event.target.checked })} />
          <span>Amounts use a comma for decimals (1.234,56)</span>
        </label>
        <label className="check-field">
          <input type="checkbox" checked={mapping.negateAmounts} onChange={(event) => update({ negateAmounts: event.target.checked })} />
          <span>Spending is shown as a positive amount</span>
        </label>
      </div>

      <div className="mapping-preview">
        <table className="ledger-table">
          <thead>
            <tr>
              <th scope="col">Line</th>
              {columns.map((column) => (
                <th scope="col" key={column}>
                  <select
                    aria-label={`Column ${column + 1}`}
                    value={roleOf(mapping, column)}
                    onChange={(event) => setMapping(assignRole(mapping, column, event.target.value as ColumnRole))}
                  >
                    {(Object.keys(roleLabels) as ColumnRole[]).map((role) => (
                      <option key={role} value={role}>
                        {roleLabels[role]}
                      </option>
                    ))}
                  </select>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {file.rows.map((row, index) => (
              <tr key={index} className={index < mapping.headerRows ? 'skipped' : undefined}>
                <td className="numeric faint">{index + 1}</td>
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

      <label className="entry-field">
        <span>Remember these columns as (optional)</span>
        <input
          value={profileName}
          maxLength={64}
          placeholder="For example: My bank, savings CSV"
          onChange={(event) => setProfileName(event.target.value)}
        />
      </label>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button className="button button-primary" type="submit" disabled={busy}>
          {busy ? 'Importing…' : 'Import'}
        </button>
        <button className="button button-quiet" type="button" onClick={onBack}>
          Choose another file
        </button>
      </div>
    </form>
  );
}
