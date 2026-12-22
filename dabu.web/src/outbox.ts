import { api, ApiError, type EntryRequest } from './api';

export type OutboxChange =
  | { kind: 'create'; accountId: string; request: EntryRequest }
  | { kind: 'change'; accountId: string; request: EntryRequest; revision: number }
  | { kind: 'delete'; accountId: string; entryId: string; revision: number };

export type OutboxItem = OutboxChange & { key: string; error?: string };

const conflict = 'Someone changed this entry while you were offline, so your change was not applied. Discard it and try again.';

export function isNetworkFailure(failure: unknown): boolean {
  return failure instanceof TypeError;
}

function storageKey(userId: string) {
  return `dabu.outbox.${userId}`;
}

export function readOutbox(userId: string): OutboxItem[] {
  const stored = localStorage.getItem(storageKey(userId));
  return stored ? (JSON.parse(stored) as OutboxItem[]) : [];
}

export function writeOutbox(userId: string, items: OutboxItem[]) {
  if (items.length === 0) {
    localStorage.removeItem(storageKey(userId));
  } else {
    localStorage.setItem(storageKey(userId), JSON.stringify(items));
  }
}

async function send(item: OutboxItem): Promise<'sent' | 'offline' | { error: string }> {
  try {
    switch (item.kind) {
      case 'create':
        await api.createEntry(item.request);
        break;
      case 'change':
        await api.changeEntry(item.request, item.revision);
        break;
      case 'delete':
        await api.deleteEntry(item.entryId, item.revision);
        break;
    }
    return 'sent';
  } catch (failure) {
    if (isNetworkFailure(failure)) {
      return 'offline';
    }
    if (failure instanceof ApiError && item.kind === 'delete' && failure.status === 404) {
      return 'sent';
    }
    if (failure instanceof ApiError && failure.status === 412) {
      return { error: conflict };
    }
    return { error: failure instanceof Error ? failure.message : String(failure) };
  }
}

export async function flushOutbox(items: OutboxItem[]): Promise<{ remaining: OutboxItem[]; sent: number }> {
  const remaining: OutboxItem[] = [];
  let sent = 0;
  let offline = false;
  for (const item of items) {
    if (offline || item.error) {
      remaining.push(item);
      continue;
    }
    const outcome = await send(item);
    if (outcome === 'sent') {
      sent++;
    } else if (outcome === 'offline') {
      offline = true;
      remaining.push(item);
    } else {
      remaining.push({ ...item, error: outcome.error });
    }
  }
  return { remaining, sent };
}
