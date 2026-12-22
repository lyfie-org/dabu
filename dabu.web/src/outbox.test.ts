import { afterEach, describe, expect, it, vi } from 'vitest';
import type { EntryRequest } from './api';
import { flushOutbox, readOutbox, writeOutbox, type OutboxItem } from './outbox';

const request = (id: string): EntryRequest => ({ id, bookedOn: '2026-12-18', payee: id, memo: null, tags: [], lines: [] });

const create = (id: string): OutboxItem => ({ key: id, kind: 'create', accountId: 'savings', request: request(id) });

function respond(handler: (path: string, init?: RequestInit) => Response | Promise<Response>) {
  const calls: string[] = [];
  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    calls.push(`${init?.method ?? 'GET'} ${path}`);
    return handler(path, init);
  });
  return calls;
}

describe('outbox', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
  });

  it('sends waiting changes in the order they were made', async () => {
    const calls = respond(() => new Response('{}', { status: 201 }));

    const { remaining, sent } = await flushOutbox([create('first'), create('second')]);

    expect(sent).toBe(2);
    expect(remaining).toEqual([]);
    expect(calls).toEqual(['POST /api/v1/entries', 'POST /api/v1/entries']);
  });

  it('stops at the first network failure and keeps the rest in order', async () => {
    respond(() => {
      throw new TypeError('Failed to fetch');
    });

    const { remaining, sent } = await flushOutbox([create('first'), create('second')]);

    expect(sent).toBe(0);
    expect(remaining.map((item) => item.key)).toEqual(['first', 'second']);
  });

  it('treats a delete that already happened as done', async () => {
    respond(() => new Response('{}', { status: 404 }));

    const { remaining, sent } = await flushOutbox([{ key: 'gone', kind: 'delete', accountId: 'savings', entryId: 'shop', revision: 1 }]);

    expect(sent).toBe(1);
    expect(remaining).toEqual([]);
  });

  it('keeps a change that conflicts so the person can decide', async () => {
    respond(() => new Response(JSON.stringify({ detail: 'stale' }), { status: 412 }));

    const { remaining } = await flushOutbox([{ key: 'edit', kind: 'change', accountId: 'savings', request: request('shop'), revision: 1 }]);

    expect(remaining).toHaveLength(1);
    expect(remaining[0].error).toContain('changed this entry while you were offline');
  });

  it('survives a reload through local storage', () => {
    writeOutbox('asha', [create('first')]);

    expect(readOutbox('asha')).toEqual([create('first')]);
    writeOutbox('asha', []);
    expect(readOutbox('asha')).toEqual([]);
  });
});
