const shellCache = 'dabu-shell-v1';
const dataCache = 'dabu-data-v1';
const neverCached = ['/api/v1/session', '/api/v1/security', '/api/v1/updates', '/api/v1/sessions', '/health'];

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((names) => Promise.all(names.filter((name) => name !== shellCache && name !== dataCache).map((name) => caches.delete(name))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const request = event.request;
  const url = new URL(request.url);
  if (request.method !== 'GET' || url.origin !== self.location.origin || neverCached.some((path) => url.pathname.startsWith(path))) {
    return;
  }

  if (url.pathname.startsWith('/api/')) {
    event.respondWith(networkFirst(request, dataCache, request));
  } else if (request.mode === 'navigate') {
    event.respondWith(networkFirst(request, shellCache, '/index.html'));
  } else {
    event.respondWith(cacheFirst(request));
  }
});

async function networkFirst(request, cacheName, cacheKey) {
  const cache = await caches.open(cacheName);
  try {
    const response = await fetch(request);
    if (response.ok) {
      await cache.put(cacheKey, response.clone());
    }
    return response;
  } catch (failure) {
    const cached = await cache.match(cacheKey);
    if (cached) {
      return cached;
    }
    throw failure;
  }
}

async function cacheFirst(request) {
  const cache = await caches.open(shellCache);
  const cached = await cache.match(request);
  if (cached) {
    return cached;
  }
  const response = await fetch(request);
  if (response.ok) {
    await cache.put(request, response.clone());
  }
  return response;
}
