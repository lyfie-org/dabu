import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { UploadSimple } from '@phosphor-icons/react';
import { api, type Account, type AccountSources } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate, localDate } from '../../dates';

export function AccountSourcesPanel({ account }: { account: Account }) {
  const { settings, locale } = useAppData();
  const [sources, setSources] = useState<AccountSources>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    api
      .accountSources(account.id)
      .then((loaded) => {
        setSources(loaded);
        setFailed(false);
      })
      .catch(() => setFailed(true));
  }, [account]);

  if (!sources) {
    return failed ? <p className="faint">Your imported files couldn&rsquo;t be loaded.</p> : null;
  }

  return (
    <section className="section" aria-labelledby="account-sources-heading">
      <div className="section-head">
        <h2 id="account-sources-heading" className="section-title">
          Imported files
        </h2>
        {!account.closed && (
          <Link className="text-button" to={`/import?account=${account.id}`}>
            <UploadSimple size={16} />
            Import
          </Link>
        )}
      </div>
      {sources.batches.length > 0 && (
        <ul className="rows group">
          {sources.batches.map((batch) => (
            <li key={batch.id} className="row">
              <span className="row-text">
                <a href={`/api/v1/files/${batch.sha256}`}>{batch.fileName}</a>
                <small>{formatDate(localDate(batch.createdAt), settings.dateFormat, locale)}</small>
              </span>
              <span className="row-value">
                {batch.added} new
                {batch.pending > 0 && (
                  <small>
                    <Link to="/review">{batch.pending} to review</Link>
                  </small>
                )}
              </span>
            </li>
          ))}
        </ul>
      )}
      <p className="faint">
        {sources.imported} imported, {sources.byHand} added by hand
      </p>
    </section>
  );
}
