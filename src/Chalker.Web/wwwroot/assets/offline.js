// Opening without a network: the service worker, the offline bar and persistent storage.

// Lets the app open without a network (ADR 0025). The same worker shows the notifications.
navigator.serviceWorker?.register('/sw.js').catch(() => {});

// Has the service worker copy the pages to the phone while a signed-in athlete uses the app (#193). Also where the site
// has no logbook left (#1139): it lists none, so the copies go.
const keepPages = async () => {
  const { kept, gone } = document.body.dataset;
  if (kept || !(gone || document.querySelector('.mainnav')) || document.visibilityState !== 'visible') return;
  const registration = await navigator.serviceWorker?.ready;
  registration?.active?.postMessage('keep');
};
keepPages();
document.addEventListener('visibilitychange', keepPages);

// The offline signal (#193): a bar while the server cannot be reached, another for a moment once it can again.
// Offline, only what the outbox takes can be written, such as a new record: the other buttons and links that would
// write are set aside.
{
  const off = document.querySelector('[data-net="off"]');
  const on = document.querySelector('[data-net="on"]');
  const { kept, down } = document.body.dataset;
  const writes = 'form[method="post"]:not([data-signout]):not([data-outbox]:not([data-outbox=""])) button:not([data-act]), form[data-outbox]:not([data-outbox=""]) button[name="Action"]:not([data-act]), form[data-outbox-never="yes"] button[type="submit"], a[href]';
  const writing = /\/(new|edit|delete|remove|plan)$|^\/bug-report/;
  let offline = false;
  let probing;

  // A page kept on the phone opens offline, and what it enters is queued (#199, #200).
  const isKept = async (path) => Boolean(await window.caches?.match(path, { cacheName: 'chalker-pages', ignoreSearch: true }));

  const setAside = (aside) => {
    for (const control of document.querySelectorAll(writes)) {
      if (control instanceof HTMLButtonElement) {
        if (aside && !control.disabled) {
          control.disabled = true;
          control.dataset.aside = '';
        } else if (!aside && 'aside' in control.dataset) {
          control.disabled = false;
          delete control.dataset.aside;
        }
      } else if (writing.test(new URL(control.href).pathname)) {
        const { pathname } = new URL(control.href);
        if (!aside) control.removeAttribute('aria-disabled');
        else {
          isKept(pathname).then((kept) => {
            if (!kept && offline) control.setAttribute('aria-disabled', 'true');
          });
        }
      }
    }
  };

  const reachable = async () => {
    try {
      return (await fetch('/offline', { cache: 'no-store', signal: AbortSignal.timeout(2000) })).ok;
    } catch {
      return false;
    }
  };

  // Remembered from one page to the next: the athlete may open another before this one has seen the server again.
  const WAS_OFFLINE = 'wasOffline';

  const showBack = () => {
    sessionStorage.removeItem(WAS_OFFLINE);
    on.hidden = false;
    setTimeout(() => { on.hidden = true; }, 4000);
  };

  // A copy is replaced by the page itself; a page from the server only loses its bar.
  const goOnline = async () => {
    if (!offline || !(await reachable()) || !offline) return;
    offline = false;
    clearInterval(probing);
    if (kept || down) {
      document.dispatchEvent(new Event('chalker:online'));
      location.reload();
      return;
    }
    off.hidden = true;
    setAside(false);
    document.dispatchEvent(new Event('chalker:online'));
    showBack();
  };

  const goOffline = () => {
    if (offline) return;
    offline = true;
    sessionStorage.setItem(WAS_OFFLINE, '1');
    on.hidden = true;
    off.hidden = false;
    setAside(true);
    document.dispatchEvent(new Event('chalker:offline'));
    // The browser may report a network while the server cannot be reached.
    probing = setInterval(goOnline, 15000);
  };

  if (off) {
    for (const bar of [off, on]) bar.setAttribute('role', 'status');
    if (kept) {
      const time = off.querySelector('time');
      time.dateTime = kept;
      time.textContent = new Intl.DateTimeFormat('fr-FR', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }).format(new Date(kept));
      off.querySelector('[data-net-kept]').hidden = false;
    }
    window.addEventListener('offline', goOffline);
    // The session form copies lines while offline (#198).
    document.addEventListener('chalker:changed', () => {
      if (offline) setAside(true);
    });
    // A post of the outbox that got no answer (#196).
    document.addEventListener('chalker:unreachable', goOffline);
    // A phone reports its network a little before requests get through: ask again shortly after.
    window.addEventListener('online', () => [0, 1500, 5000].forEach((delay) => setTimeout(goOnline, delay)));
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') goOnline();
    });
    document.addEventListener('click', (event) => {
      if (offline && event.target.closest?.('a[aria-disabled="true"]')) event.preventDefault();
    });
    if (kept || down || !navigator.onLine) {
      goOffline();
    } else if (sessionStorage.getItem(WAS_OFFLINE)) {
      showBack();
    }
  }
}

// Asks the browser not to evict what is stored; the profile says so when it refuses (#192).
navigator.storage?.persist?.().then((kept) => {
  const notice = document.querySelector('[data-not-persisted]');
  if (notice) notice.hidden = kept;
}).catch(() => {});
