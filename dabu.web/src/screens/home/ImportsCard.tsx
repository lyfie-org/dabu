import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { EnvelopeSimple, FileText } from '@phosphor-icons/react';
import { api, type ImportBatch } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, localDate } from '../../dates';

const shown = 4;

export function ImportsCard() {
  const { accounts, settings, locale } = useAppData();
  const [batches, setBatches] = useState<ImportBatch[]>();
  const accountName = (id: string) => accounts.find((account) => account.id === id)?.name ?? '';

  useEffect(() => {
    api
      .imports(null)
      .then((loaded) => setBatches([...loaded].sort((first, second) => second.createdAt.localeCompare(first.createdAt)).slice(0, shown)))
      .catch(() => setBatches([]));
  }, []);

  return (
    <section className="card card-imports" aria-labelledby="imports-heading">
      <div className="card-head">
        <h2 id="imports-heading">Latest imports</h2>
        <Link to="/import" className="card-link">
          Import
        </Link>
      </div>
      {batches && batches.length === 0 && (
        <p className="faint">
          Nothing imported yet. <Link to="/import">Bring in a statement</Link> and Dabu will match it to your ledger.
        </p>
      )}
      {batches && batches.length > 0 && (
        <ul className="import-rows">
          {batches.map((batch) => (
            <li key={batch.id}>
              <span className="account-icon">{batch.fromAlerts > 0 ? <EnvelopeSimple /> : <FileText />}</span>
              <span className="import-row-name">
                {batch.fileName}
                <small>
                  {accountName(batch.accountId)} &middot; {formatDate(localDate(batch.createdAt), settings.dateFormat, locale)}
                </small>
              </span>
              <span className="import-row-counts">
                {batch.added} added
                {batch.pending > 0 && <small>{batch.pending} waiting</small>}
              </span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
