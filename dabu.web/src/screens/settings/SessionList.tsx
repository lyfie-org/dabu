import { api, type Session } from '../../api';
import { deviceName } from './deviceName';

type SessionListProps = {
  sessions: Session[];
  onChanged: () => void;
};

export function SessionList({ sessions, onChanged }: SessionListProps) {
  const hasOthers = sessions.some((session) => !session.current);
  const ordered = [...sessions].sort((first, second) => Number(second.current) - Number(first.current));

  async function end(id: string) {
    await api.endSession(id);
    onChanged();
  }

  async function endOthers() {
    await api.endOtherSessions();
    onChanged();
  }

  return (
    <>
      <ul className="rows group">
        {ordered.map((session) => (
          <li key={session.id} className="row">
            <span className="row-text">
              {deviceName(session.userAgent)}
              <small>{session.current ? 'This device' : `Last active ${new Date(session.lastSeenAt).toLocaleDateString()}`}</small>
            </span>
            {!session.current && (
              <button className="button button-quiet" type="button" onClick={() => end(session.id)}>
                Sign out
              </button>
            )}
          </li>
        ))}
      </ul>
      {hasOthers && (
        <button className="text-button button-danger" type="button" onClick={endOthers}>
          Sign out everywhere else
        </button>
      )}
    </>
  );
}
