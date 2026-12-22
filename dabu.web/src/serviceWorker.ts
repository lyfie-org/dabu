const dataCache = 'dabu-data-v1';

export function registerServiceWorker() {
  if ('serviceWorker' in navigator) {
    navigator.serviceWorker.register('/sw.js');
  }
}

export async function forgetCachedData() {
  if ('caches' in window) {
    await caches.delete(dataCache);
  }
}
