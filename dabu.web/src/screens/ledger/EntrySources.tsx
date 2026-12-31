import { useEffect, useState } from 'react';
import { api, type EntrySource, type Revision } from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';

export function EntrySources({ entryId }: { entryId: string }) {
  const { settings, locale } = useAppData();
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
    return failed ? <p className="faint">This couldn&rsquo;t be loaded.</p> : null;
  }

  const day = (instant: string) => formatDate(instant.slice(0, 10), settings.dateFormat, locale);

  return (
    <div className="entry-sources">
      {sources.length === 0 && <p>You added this by hand.</p>}
      {sources.map((source) => (
        <div key={source.rowId} className="entry-source">
          <p>
            Line {source.lineNumber} of <a href={`/api/v1/files/${source.sha256}`}>{source.fileName}</a>, imported {day(source.importedAt)}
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
      {revisions.length > 0 && <p className="faint">Last edited {day(revisions[revisions.length - 1].recordedAt)}</p>}
    </div>
  );
}
