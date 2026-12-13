// The outbox (ADR 0025): a change that cannot reach the server is kept on the phone and sent later, exactly once.
// It holds no text: what it says is in the page, hidden. Forms marked data-outbox go through it.

const REPLAY = { 'Chalker-Replay': '1' };
// How long a post is waited for before its fields are kept instead.
const ANSWER_WITHIN = 8000;
const UNREACHABLE = [429, 500, 502, 503, 504];

const done = (request) => new Promise((resolve, reject) => {
  request.onsuccess = () => resolve(request.result);
  request.onerror = () => reject(request.error);
});

// The keys grow with each item, so the store gives them back in the order they were made.
const store = async (mode, act) => {
  const open = indexedDB.open('chalker', 1);
  open.onupgradeneeded = () => open.result.createObjectStore('outbox', { keyPath: 'id', autoIncrement: true });
  const database = await done(open);
  try {
    const transaction = database.transaction('outbox', mode);
    const result = await done(act(transaction.objectStore('outbox')));
    if (mode === 'readwrite') {
      await new Promise((resolve, reject) => {
        transaction.oncomplete = resolve;
        transaction.onabort = () => reject(transaction.error);
      });
    }
    return result;
  } finally {
    database.close();
  }
};

const items = () => store('readonly', (outbox) => outbox.getAll());
const count = () => store('readonly', (outbox) => outbox.count());

const post = (action, fields) => fetch(action, {
  method: 'POST',
  headers: REPLAY,
  body: new URLSearchParams(fields),
  redirect: 'manual',
  cache: 'no-store',
  signal: AbortSignal.timeout(ANSWER_WITHIN),
});

const show = (selector, shown) => {
  for (const element of document.querySelectorAll(selector)) element.hidden = !shown;
};

// The server's messages, taken from the form it sends back.
const messagesOf = (html) => [...new DOMParser().parseFromString(html, 'text/html').querySelectorAll('.error-msg')]
  .map((message) => message.textContent.trim());

let sending = false;
const send = async () => {
  if (sending || !navigator.onLine) return;
  sending = true;
  try {
    const waiting = (await items()).filter((item) => item.state === 'waiting');
    show('[data-outbox-signin]', false);
    if (waiting.length === 0) return;
    const answer = await fetch('/outbox/session', { headers: REPLAY, redirect: 'manual', cache: 'no-store' });
    if (answer.status === 401) {
      show('[data-outbox-signin]', true);
      return;
    }
    if (!answer.ok) return;
    const { athlete, token } = await answer.json();
    // Another athlete's changes stay, unseen, until they sign in again.
    for (const item of waiting.filter((each) => each.athlete === athlete)) {
      const fields = item.fields.filter(([name]) => name !== '__RequestVerificationToken');
      const response = await post(item.action, [...fields, ['__RequestVerificationToken', token]]);
      if (response.status === 204) {
        await store('readwrite', (outbox) => outbox.delete(item.id));
      } else if (response.status === 422 || response.status === 404) {
        // Refused: kept with what the server says, and the next ones go on.
        const messages = response.status === 422 ? messagesOf(await response.text()) : [];
        await store('readwrite', (outbox) => outbox.put({ ...item, state: 'refused', messages }));
      } else {
        // No answer to trust: the rest waits too, to keep the order.
        if (response.status === 401) show('[data-outbox-signin]', true);
        return;
      }
    }
  } catch {
    // The server cannot be reached; tried again later.
  } finally {
    sending = false;
  }
};

// One sender at a time, whatever the number of windows.
const sendAlone = () => (navigator.locks
  ? navigator.locks.request('chalker-outbox', { ifAvailable: true }, (lock) => (lock ? send() : null))
  : send());

const dismiss = () => document.querySelector('[data-outbox-queued]')?.remove();

const keep = async (form, fields) => {
  const address = new URL(form.getAttribute('action') || location.href, location.href);
  await store('readwrite', (outbox) => outbox.add({
    athlete: document.body.dataset.athlete,
    action: address.pathname + address.search,
    fields,
    createdAt: new Date().toISOString(),
    state: 'waiting',
  }));
  navigator.storage?.persist?.().catch(() => {});
  form.reset();
  // The next entry of this form is another operation.
  form.elements.Operation.value = crypto.randomUUID();
  dismiss();
  const template = document.querySelector('[data-outbox-queued-template]');
  document.querySelector('main').prepend(template.content.cloneNode(true));
  document.querySelector('[data-outbox-queued]').scrollIntoView({ block: 'nearest' });
};

for (const form of document.querySelectorAll('form[data-outbox]')) {
  const operation = document.createElement('input');
  operation.type = 'hidden';
  operation.name = 'Operation';
  operation.defaultValue = crypto.randomUUID();
  form.append(operation);

  let busy = false;
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    if (busy) return;
    busy = true;
    dismiss();
    const fields = [...new FormData(form)];
    try {
      const response = navigator.onLine ? await post(form.getAttribute('action') || location.href, fields).catch(() => null) : null;
      if (response?.status === 204) {
        location.assign(response.headers.get('Chalker-Location') ?? '/');
      } else if (!response || response.status === 401 || UNREACHABLE.includes(response.status)) {
        await keep(form, fields);
        if (response?.status === 401) show('[data-outbox-signin]', true);
      } else {
        // Refused, or anything else: the server's own page says it.
        form.submit();
      }
    } catch {
      // The phone would not keep it: the plain post is the last chance.
      form.submit();
    } finally {
      busy = false;
    }
  });
}

window.addEventListener('online', sendAlone);
document.addEventListener('chalker:online', sendAlone);
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'visible') sendAlone();
});
setInterval(sendAlone, 30000);
if (!document.body.dataset.kept) sendAlone();

window.chalkerOutbox = { count };
