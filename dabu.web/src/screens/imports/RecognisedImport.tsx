import { useState } from 'react';
import { api, type Account, type StatementFormat, type UploadedFile } from '../../api';
import { uuidv7 } from '../../ids';

type RecognisedImportProps = {
  file: UploadedFile;
  format: StatementFormat;
  account: Account;
  password: string | null;
  onImported: (batchId: string) => void;
  onChooseColumns: (() => void) | undefined;
  onBack: () => void;
};

export function RecognisedImport({ file, format, account, password, onImported, onChooseColumns, onBack }: RecognisedImportProps) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const isTable = format.file === 'table' || format.file === 'pdf';
  const wrongCurrency = file.currency !== null && file.currency !== account.currency;
  const headerIndex = isTable ? (file.guess?.headerRows ?? 1) - 1 : 0;
  const header = file.rows[headerIndex] ?? [];
  const rows = file.rows.slice(headerIndex + 1);
  const count = isTable ? file.rowCount - headerIndex - 1 : file.rowCount;

  async function importFile() {
    setBusy(true);
    try {
      const batch = await api.createImport({
        id: uuidv7(),
        accountId: account.id,
        sha256: file.sha256,
        formatId: format.id,
        profileId: null,
        password,
      });
      onImported(batch.id);
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure));
      setBusy(false);
    }
  }

  return (
    <section className="settings-section form" aria-labelledby="recognised-file">
      <h2 id="recognised-file">
        {file.name} into {account.name}
      </h2>
      <p className="lead">
        Dabu recognised this as <strong>{format.name}</strong>
        {file.currency ? ` in ${file.currency}` : ''}, so there are no columns to choose. {count}{' '}
        {isTable ? `${count === 1 ? 'row' : 'rows'} below the header` : `${count === 1 ? 'transaction' : 'transactions'} in the file`}
        {rows.length < count ? `; the first ${rows.length} are shown` : ''}.
      </p>
      {wrongCurrency && (
        <p className="error" role="alert">
          This statement is in {file.currency}, but {account.name} is kept in {account.currency}. Choose another account.
        </p>
      )}
      <div className="mapping-preview">
        <table className="ledger-table">
          <thead>
            <tr>
              {header.map((cell, column) => (
                <th scope="col" key={column}>
                  {cell}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => (
              <tr key={index}>
                {row.map((cell, column) => (
                  <td key={column}>{cell}</td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button className="button button-primary" type="button" disabled={busy || wrongCurrency} onClick={importFile}>
          {busy ? 'Importing…' : 'Import'}
        </button>
        {onChooseColumns && (
          <button className="button button-quiet" type="button" onClick={onChooseColumns}>
            Choose the columns myself
          </button>
        )}
        <button className="button button-quiet" type="button" onClick={onBack}>
          Choose another file
        </button>
      </div>
    </section>
  );
}
