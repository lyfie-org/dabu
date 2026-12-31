import { useState } from 'react';
import { SealCheck } from '@phosphor-icons/react';
import { api, type Account, type StatementFormat, type UploadedFile } from '../../api';
import { ErrorText } from '../../components/ErrorText';
import { failureText } from '../../failure';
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
      setError(failureText(failure));
      setBusy(false);
    }
  }

  return (
    <section className="card form" aria-labelledby="recognised-file">
      <div className="recognised">
        <SealCheck size={32} weight="duotone" aria-hidden="true" />
        <div>
          <h2 id="recognised-file">{format.name}</h2>
          <p className="lead">
            {count} {count === 1 ? 'transaction' : 'transactions'} for {account.name}
          </p>
        </div>
      </div>
      {wrongCurrency && (
        <ErrorText>
          {`This statement is in ${file.currency}, but ${account.name} is in ${account.currency}. Choose another account.`}
        </ErrorText>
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
      <ErrorText>{error}</ErrorText>
      <div className="form-actions">
        <button className="button button-primary" type="button" disabled={busy || wrongCurrency} onClick={importFile}>
          {busy ? 'Importing…' : 'Import'}
        </button>
        <button className="button button-quiet" type="button" onClick={onBack}>
          Back
        </button>
        {onChooseColumns && (
          <button className="text-button" type="button" onClick={onChooseColumns}>
            Looks wrong? Set the columns yourself
          </button>
        )}
      </div>
    </section>
  );
}
