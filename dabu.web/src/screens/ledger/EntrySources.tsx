import { useEffect, useState } from 'react';
import { api, type EntrySource, type Revision } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';

export function EntrySources({ entryId }: { entryId: string }) {
  const { accounts, settings, locale } = useAppData();
  const [sources, setSources] = useState<EntrySource[]>();
  const [revisions, setRevisions] = useState<Revision[]>([]);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    Promise.all([api.entrySources(entryId), api.entryRevisions(entryId)])
      .then(([found, edits]) => {
        setSources(found);
        setRevisions(edits);
      })
      .catch(() => setFailed(true));
  }, [entryId]);

  if (!sources) {
    return failed ? <p className="faint">Could not load where this entry came from.</p> : null;
  }

  const day = (instant: string) => formatDate(instant.slice(0, 10), settings.dateFormat, locale);

  return (
    <section className="settings-section entry-sources" aria-labelledby="entry-sources-heading">
      <h2 id="entry-sources-heading">Where this came from</h2>
      {sources.length === 0 && <p className="lead">Entered by hand.</p>}
      {sources.map((source) => (
        <div key={source.rowId} className="entry-source">
          <p>
            Line {source.lineNumber} of <a href={`/api/v1/files/${source.sha256}`}>{source.fileName}</a>, imported into{' '}
            {accounts.find((account) => account.id === source.accountId)?.name} on {day(source.importedAt)}
            {source.status === 'linked' ? ', matched to this entry' : ''}. Read with {source.parser}.
          </p>
          <dl className="source-cells">
            {source.cells.map((cell, index) =>
              cell.trim() ? (
                <div key={index}>
                  <dt>{source.header[index]?.trim() || `Column ${index + 1}`}</dt>
                  <dd>{cell}</dd>
                </div>
              ) : null,
            )}
          </dl>
        </div>
      ))}
      <p className="faint">
        {revisions.length === 0
          ? 'Not changed since it was recorded.'
          : `Changed ${revisions.length} ${revisions.length === 1 ? 'time' : 'times'}, last on ${day(revisions[revisions.length - 1].recordedAt)}.`}
      </p>
    </section>
  );
}
