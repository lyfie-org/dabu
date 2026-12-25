import { useState } from 'react';
import { api, type Account, type StatementFormat, type UploadedFile } from '../../api';
import { uuidv7 } from '../../ids';

type RecognisedImportProps = {
  file: UploadedFile;
  format: StatementFormat;
  account: Account;
  onImported: (batchId: string) => void;
  onChooseColumns: (() => void) | undefined;
  onBack: () => void;
};

export function RecognisedImport({ file, format, account, onImported, onChooseColumns, onBack }: RecognisedImportProps) {
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const isTable = format.file === 'table';
  const wrongCurrency = file.currency !== null && file.currency !== account.currency;
  const header = isTable ? undefined : file.rows[0];
  const rows = isTable ? file.rows : file.rows.slice(1);
  const skipped = file.guess ? file.guess.headerRows : 0;

  async function importFile() {
    setBusy(true);
    try {
      const batch = await api.createImport({
        id: uuidv7(),
        accountId: account.id,
        sha256: file.sha256,
        formatId: format.id,
        profileId: null,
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
        {file.currency ? ` in ${file.currency}` : ''}, so there are no columns to choose. {file.rowCount}{' '}
        {isTable ? (file.rowCount === 1 ? 'row' : 'rows') : file.rowCount === 1 ? 'transaction' : 'transactions'} in the file
        {rows.length < file.rowCount ? `; the first ${rows.length} are shown` : ''}.
      </p>
      {wrongCurrency && (
        <p className="error" role="alert">
          This statement is in {file.currency}, but {account.name} is kept in {account.currency}. Choose another account.
        </p>
      )}
      <div className="mapping-preview">
        <table className="ledger-table">
          {header && (
            <thead>
              <tr>
                {header.map((cell, column) => (
                  <th scope="col" key={column}>
                    {cell}
                  </th>
                ))}
              </tr>
            </thead>
          )}
          <tbody>
            {rows.map((row, index) => (
              <tr key={index} className={isTable && index < skipped ? 'skipped' : undefined}>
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
