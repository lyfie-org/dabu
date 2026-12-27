import { useEffect, useState } from 'react';
import { Link } from 'react-router';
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
    return failed ? <p className="faint">Could not load where this balance comes from.</p> : null;
  }

  return (
    <section className="settings-section" aria-labelledby="account-sources-heading">
      <div className="panel-row">
        <h2 id="account-sources-heading">Where the balance comes from</h2>
        {!account.closed && (
          <Link className="button button-quiet" to={`/import?account=${account.id}`}>
            Import a statement
          </Link>
        )}
      </div>
      <p>
        {sources.imported} {sources.imported === 1 ? 'entry' : 'entries'} from statements and email alerts, {sources.byHand} entered by
        hand.
        {sources.alerts > 0 && ` ${sources.alerts} ${sources.alerts === 1 ? 'alert has' : 'alerts have'} been read from email.`}
      </p>
      {sources.batches.length > 0 && (
        <div className="table-scroll">
          <table className="ledger-table">
            <thead>
              <tr>
                <th scope="col">File</th>
                <th scope="col">Imported</th>
                <th scope="col" className="numeric">
                  New
                </th>
                <th scope="col" className="numeric">
                  Already there
                </th>
                <th scope="col" className="numeric">
                  Waiting
                </th>
              </tr>
            </thead>
            <tbody>
              {sources.batches.map((batch) => (
                <tr key={batch.id}>
                  <td>
                    <a href={`/api/v1/files/${batch.sha256}`}>{batch.fileName}</a>
                  </td>
                  <td>{formatDate(localDate(batch.createdAt), settings.dateFormat, locale)}</td>
                  <td className="numeric">{batch.added}</td>
                  <td className="numeric">{batch.duplicates}</td>
                  <td className="numeric">{batch.pending > 0 ? <Link to="/review">{batch.pending}</Link> : 0}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
