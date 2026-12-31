import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { CaretRight, EnvelopeSimple, FileText } from '@phosphor-icons/react';
import { api, type ImportBatch } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, localDate } from '../../dates';

const shown = 5;

export function RecentImports() {
  const { accounts, settings, locale } = useAppData();
  const [batches, setBatches] = useState<ImportBatch[]>([]);
  const accountName = (id: string) => accounts.find((account) => account.id === id)?.name ?? '';

  useEffect(() => {
    api
      .imports(null)
      .then((loaded) => setBatches([...loaded].sort((first, second) => second.createdAt.localeCompare(first.createdAt)).slice(0, shown)))
      .catch(() => setBatches([]));
  }, []);

  if (batches.length === 0) {
    return null;
  }

  return (
    <section className="section" aria-labelledby="recent-imports">
      <h2 id="recent-imports" className="section-title">
        Recent
      </h2>
      <ul className="rows group">
        {batches.map((batch) => (
          <li key={batch.id}>
            <Link to={`/import?batch=${batch.id}`} className="row row-link">
              <span className="row-icon">{batch.fromAlerts > 0 ? <EnvelopeSimple weight="duotone" /> : <FileText weight="duotone" />}</span>
              <span className="row-text">
                {batch.fileName}
                <small>
                  {accountName(batch.accountId)} · {formatDate(localDate(batch.createdAt), settings.dateFormat, locale)}
                </small>
              </span>
              <span className="row-value">
                {batch.added} new
                {batch.pending > 0 && <small>{batch.pending} to review</small>}
              </span>
              <CaretRight className="row-arrow" size={16} aria-hidden="true" />
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
