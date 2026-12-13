// Chalker's service worker. It shows the notifications the server pushes and opens the app when one is tapped
// (ADR 0027), and it lets the app open without a network (ADR 0025). It holds no text: the server sends it written.
// It keeps the static files and the "needs the network" page, nothing personal.
const CACHE = 'chalker-static';
const OFFLINE = '/offline';
// What that page needs. The fonts and icons have no version in their address.
const SHELL = [OFFLINE, '/css/tokens.css', '/css/chalker.css', '/assets/chalker.js', '/assets/htmx/htmx.min.js',
  '/assets/fonts/barlow-condensed-700-latin.woff2', '/assets/icons.svg', '/assets/favicon.svg'];

self.addEventListener('install', (event) => {
  event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll(SHELL)));
});

self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

// An address with a version (?v=) never changes its content: the copy answers. A version not seen yet means a new
// release, so the older copies of the file go and the offline page is fetched again.
const versioned = async (request, path) => {
  const cache = await caches.open(CACHE);
  const copy = await cache.match(request);
  if (copy) return copy;
  try {
    const response = await fetch(request);
    if (response.ok) {
      await cache.delete(request, { ignoreSearch: true });
      await cache.put(request, response.clone());
      cache.add(OFFLINE).catch(() => {});
    }
    return response;
  } catch (error) {
    // Without a network, any version of the file is better than none.
    const older = await cache.match(path, { ignoreSearch: true });
    if (older) return older;
    throw error;
  }
};

// Any other static file comes from the server while it answers.
const fresh = async (request) => {
  const cache = await caches.open(CACHE);
  try {
    const response = await fetch(request);
    if (response.ok) await cache.put(request, response.clone());
    return response;
  } catch (error) {
    const copy = await cache.match(request, { ignoreSearch: true });
    if (copy) return copy;
    throw error;
  }
};

self.addEventListener('fetch', (event) => {
  const { request } = event;
  const url = new URL(request.url);
  if (request.method !== 'GET' || url.origin !== self.location.origin) return;
  if (request.mode === 'navigate') {
    // Pages come from the server, never from a copy.
    event.respondWith(fetch(request).catch(() => caches.match(OFFLINE)));
  } else if (url.pathname.startsWith('/css/') || url.pathname.startsWith('/assets/')) {
    event.respondWith(url.searchParams.has('v') ? versioned(request, url.pathname) : fresh(request));
  }
});
self.addEventListener('push', (event) => {
  const { title, body, url } = event.data.json();
  event.waitUntil(self.registration.showNotification(title, { body, icon: '/assets/icons/icon-192.png', data: { url } }));
});

// Brings forward the window already on the page the notification names, else opens one.
const open = async (path) => {
  const url = new URL(path, self.location.origin).href;
  const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
  const there = windows.find((window) => window.url === url);
  return there ? there.focus() : self.clients.openWindow(url);
};

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  event.waitUntil(open(event.notification.data.url));
});
