import { vi } from 'vitest';

type Route = (body: unknown) => { status: number; json?: unknown };

export function fakeServer(routes: Record<string, Route>) {
  const requests: { route: string; body: unknown }[] = [];

  vi.stubGlobal('fetch', async (path: string, init?: RequestInit) => {
    const route = `${init?.method ?? 'GET'} ${path}`;
    const body = init?.body ? JSON.parse(String(init.body)) : undefined;
    requests.push({ route, body });

    const handler = routes[route];
    const { status, json } = handler ? handler(body) : { status: 404 };
    return new Response(json === undefined ? null : JSON.stringify(json), {
      status,
      headers: { 'Content-Type': 'application/json' },
    });
  });

  return requests;
}
