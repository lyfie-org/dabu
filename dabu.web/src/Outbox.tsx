import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { useAppData } from './AppData';
import { uuidv7 } from './ids';
import { flushOutbox, readOutbox, writeOutbox, type OutboxChange, type OutboxItem } from './outbox';

type Outbox = {
  items: OutboxItem[];
  online: boolean;
  syncedCount: number;
  enqueue: (change: OutboxChange) => void;
  discard: (key: string) => void;
};

const OutboxContext = createContext<Outbox | null>(null);
const retryEvery = 30_000;

export function useOutbox(): Outbox {
  const outbox = useContext(OutboxContext);
  if (!outbox) {
    throw new Error('useOutbox must be used inside OutboxProvider.');
  }
  return outbox;
}

export function OutboxProvider({ userId, children }: { userId: string; children: ReactNode }) {
  const [items, setItems] = useState<OutboxItem[]>(() => readOutbox(userId));
  const [online, setOnline] = useState(() => navigator.onLine);
  const [syncedCount, setSyncedCount] = useState(0);
  const flushing = useRef(false);
  const { reloadAccounts } = useAppData();

  const save = useCallback(
    (next: OutboxItem[]) => {
      writeOutbox(userId, next);
      setItems(next);
    },
    [userId],
  );

  const flush = useCallback(async () => {
    const pending = readOutbox(userId);
    if (flushing.current || pending.every((item) => item.error)) {
      return;
    }
    flushing.current = true;
    const { remaining, sent } = await flushOutbox(pending);
    flushing.current = false;
    save(remaining);
    if (sent > 0) {
      await reloadAccounts();
      setSyncedCount((count) => count + sent);
    }
  }, [reloadAccounts, save, userId]);

  useEffect(() => {
    const goOnline = () => {
      setOnline(true);
      flush();
    };
    const goOffline = () => setOnline(false);
    window.addEventListener('online', goOnline);
    window.addEventListener('offline', goOffline);
    const firstAttempt = window.setTimeout(flush, 0);
    const retries = window.setInterval(flush, retryEvery);
    return () => {
      window.removeEventListener('online', goOnline);
      window.removeEventListener('offline', goOffline);
      window.clearTimeout(firstAttempt);
      window.clearInterval(retries);
    };
  }, [flush]);

  const enqueue = useCallback(
    (change: OutboxChange) => save([...readOutbox(userId), { ...change, key: uuidv7() }]),
    [save, userId],
  );

  const discard = useCallback((key: string) => save(readOutbox(userId).filter((item) => item.key !== key)), [save, userId]);

  return <OutboxContext.Provider value={{ items, online, syncedCount, enqueue, discard }}>{children}</OutboxContext.Provider>;
}

export function SyncBanner() {
  const { items, online, discard } = useOutbox();
  const failed = items.filter((item) => item.error);
  const waiting = items.length - failed.length;

  if (items.length === 0 && online) {
    return null;
  }

  return (
    <div className="sync-banner" role="status">
      {!online && <p>You are offline. Changes stay on this device until the connection is back.</p>}
      {waiting > 0 && <p>{waiting === 1 ? '1 change is waiting to sync.' : `${waiting} changes are waiting to sync.`}</p>}
      {failed.map((item) => (
        <p key={item.key} className="sync-failed">
          {item.error}
          <button className="button button-quiet" type="button" onClick={() => discard(item.key)}>
            Discard
          </button>
        </p>
      ))}
    </div>
  );
}
