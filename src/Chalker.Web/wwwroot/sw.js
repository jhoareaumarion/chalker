// Chalker's service worker. It shows the notifications the server pushes and opens the app when one is tapped
// (ADR 0027), and it lets the app open without a network (ADR 0025). It holds no text: the server sends it written.
// What is personal goes in its own cache, for one athlete at a time, and is erased at sign-out. No token is kept.
const CACHE = 'chalker-static';
const PAGES = 'chalker-pages';
// The entry of that cache that names the athlete its copies belong to. No page has this address.
const OWNER = '/_athlete';
// When the copies were last made.
const KEPT = '/_kept';
const STALE_AFTER = 10 * 60 * 1000;
// A change is applied some time after it is sent, the outbox waiting 8 s at most: copies listed sooner may miss it.
const SETTLING = 10 * 1000;
// How long a page is waited for when there is a copy to show instead.
const PATIENCE = 4000;
const OFFLINE = '/offline';
// What that page needs. The fonts and icons have no version in their address.
const SHELL = [OFFLINE, '/css/tokens.css', '/css/chalker.css', '/assets/outbox.js', '/assets/htmx/htmx.min.js',
  '/assets/session-form.js', '/assets/movement-picker.js', '/assets/wheel.js', '/assets/steps-sets.js', '/assets/steps-edit.js', '/assets/steps.js',
  '/assets/skills.js',
  '/assets/sessions.js', '/assets/offline.js', '/assets/account.js', '/assets/run.js', '/assets/chalker.js',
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

// Erases the copies when a page of another athlete arrives: on a shared phone, after a sign-in that no sign-out
// preceded.
const claim = async (athlete) => {
  if (!athlete) return;
  const kept = await (await caches.open(PAGES)).match(OWNER);
  if (kept && (await kept.text()) === athlete) return;
  await caches.delete(PAGES);
  await (await caches.open(PAGES)).put(OWNER, new Response(athlete));
};

// Copies (#193): the pages the server lists are fetched one after the other while the app is open. A change sent
// to the server makes them stale and starts the run again; a sign-out stops it until a page of an athlete arrives.
let generation = 0;
let signedOut = false;
let running = null;
let changedAt = 0;
// The last change marking the copies stale: a run must not read the mark it is about to lose.
let staling = Promise.resolve();

const pause = (ms) => new Promise((done) => setTimeout(done, ms));

// A redirect is left unfollowed: it means the sign-in has ended, and the copies stay as they are. The header tells the
// server that the page is for the copies, which carry no weight (#890, ADR 0059).
const ask = async (url) => {
  const options = { redirect: 'manual', cache: 'no-store', headers: { 'Chalker-Copy': '1' } };
  const response = await fetch(url, options);
  if (response.status !== 429) return response;
  await pause(1000);
  return fetch(url, options);
};

// No token goes to the phone, and the page says when it was copied.
const copyOf = (html, version) => new Response(
  html.replace(/<input[^>]*name="__RequestVerificationToken"[^>]*>/g, '')
    .replace(/<body(?=[\s>])/, `<body data-kept="${new Date().toISOString()}"`),
  { headers: { 'Content-Type': 'text/html; charset=utf-8', ...(version ? { 'Chalker-Version': version } : {}) } });

const keep = async () => {
  const run = generation;
  const began = Date.now();
  await staling;
  const stamp = await (await caches.match(KEPT, { cacheName: PAGES }))?.text();
  if (stamp && Date.now() - Number(stamp) < STALE_AFTER) return;
  const listed = await ask('/offline/pages');
  if (!listed.ok) return;
  const { athlete, pages } = await listed.json();
  await claim(athlete);
  const cache = await caches.open(PAGES);
  for (const page of pages) {
    // The pages that edit an entry are heavy and many: one is fetched again only when the entry changed (#200).
    if (page.version && (await cache.match(page.as))?.headers.get('Chalker-Version') === page.version) continue;
    await pause(150);
    const response = await ask(page.url);
    // Gone since it was listed.
    if (response.status === 404) continue;
    if (!response.ok || response.headers.get('Chalker-Athlete') !== athlete) return;
    const html = await response.text();
    if (run !== generation) return;
    await cache.put(page.as, copyOf(html, page.version));
  }
  const listedPaths = new Set([OWNER, ...pages.map((page) => page.as)]);
  for (const request of await cache.keys()) {
    if (!listedPaths.has(new URL(request.url).pathname)) await cache.delete(request);
  }
  // Otherwise the next page asks for another run.
  if (began - changedAt > SETTLING) await cache.put(KEPT, new Response(String(Date.now())));
};

self.addEventListener('message', (event) => {
  if (event.data !== 'keep') return;
  running ??= (async () => {
    let run;
    do {
      run = generation;
      if (!signedOut) await keep().catch(() => {});
    } while (run !== generation);
  })().finally(() => { running = null; });
  event.waitUntil(running);
});

// The copy of an address: its own, else that of its path, so that /sessions?shown=40 has one too.
const copyFor = async (url) => {
  const options = { cacheName: PAGES };
  const own = await caches.match(url.pathname + url.search, options);
  // The long form of a session has no copy: that of its path is the steps, which lead back here (ADR 0054).
  if (own || url.searchParams.get('form') === 'full') return own;
  return caches.match(url.pathname, { ...options, ignoreSearch: true });
};

// Pages come from the server. The copy answers when the server cannot, or takes too long.
const navigate = async (request, url) => {
  const copy = await copyFor(url);
  const network = fetch(request).then(async (response) => {
    const athlete = response.headers.get('Chalker-Athlete');
    if (athlete) signedOut = false;
    await claim(athlete);
    return response;
  });
  if (!copy) {
    return network.catch(() => caches.match(OFFLINE));
  }
  const gateway = [502, 503, 504];
  return Promise.race([
    network.then((response) => (gateway.includes(response.status) ? copy : response), () => copy),
    pause(PATIENCE).then(() => copy),
  ]);
};

self.addEventListener('fetch', (event) => {
  const { request } = event;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  // What the Android app calls (#1149): no page uses it, and no copy of it is kept.
  if (url.pathname.startsWith('/api/')) return;
  if (request.method !== 'GET') {
    // The change goes to the server untouched; the copies are now behind it.
    generation += 1;
    changedAt = Date.now();
    signedOut = url.pathname === '/signout';
    staling = url.pathname === '/signout' ? caches.delete(PAGES) : caches.open(PAGES).then((cache) => cache.delete(KEPT));
    event.waitUntil(staling);
  } else if (request.mode === 'navigate') {
    event.respondWith(navigate(request, url));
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
