// The outbox (ADR 0025): a change that cannot reach the server is kept on the phone and sent later, exactly once.
// It holds no text: what it says is in the page, in templates or hidden. Forms marked data-outbox go through it.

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

const athlete = document.body.dataset.athlete;
const own = async () => (await items()).filter((item) => item.athlete === athlete);
const copyOf = (name) => document.querySelector(`template[data-outbox-template="${name}"]`)?.content.firstElementChild.cloneNode(true);
const when = (iso) => new Intl.DateTimeFormat('fr-FR', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }).format(new Date(iso));

// A sentence the page gives for one and for several, "{0}" standing for the number.
const counted = (element, count) => (count === 1 ? element.dataset.one : element.dataset.many.replace('{0}', count));

const show = (selector, shown) => {
  for (const element of document.querySelectorAll(selector)) element.hidden = !shown;
};

// The server's messages, taken from the form it sends back.
const messagesOf = (html) => [...new DOMParser().parseFromString(html, 'text/html').querySelectorAll('.error-msg')]
  .map((message) => message.textContent.trim());

let sendingId = null;
let allSent = false;

// The number of changes not yet sent: inside the offline bar while there is one, in a bar of its own otherwise.
const paintBars = (kept) => {
  const offline = document.querySelector('[data-net="off"]');
  const isOffline = offline ? !offline.hidden : false;
  const refused = kept.filter((item) => item.state !== 'waiting').length;

  for (const element of document.querySelectorAll('[data-outbox-offline]')) {
    element.hidden = kept.length === 0;
    const count = element.querySelector('[data-one]');
    if (count && kept.length > 0) count.textContent = counted(count, kept.length);
  }

  const bar = document.querySelector('[data-outbox-bar]');
  if (!bar) return;
  const state = isOffline ? null : refused > 0 ? 'refused' : kept.length > 0 ? 'pending' : allSent ? 'sent' : null;
  bar.hidden = state === null;
  if (state === null) return;
  bar.className = `netbar ${{ refused: 'netbar-warn', pending: 'netbar-sync', sent: 'netbar-on' }[state]}`;
  bar.setAttribute('role', 'status');
  for (const text of bar.querySelectorAll('[data-outbox-say]')) {
    text.hidden = text.dataset.outboxSay !== state;
    if (!text.hidden && text.dataset.one) text.textContent = counted(text, state === 'refused' ? refused : kept.length);
  }
  bar.querySelector('a').hidden = state === 'sent';
};

const askToDiscard = (card, item) => {
  if (card.querySelector('[data-outbox-confirm]')) return;
  const confirm = copyOf('confirm');
  confirm.querySelector('[data-outbox-no]').addEventListener('click', () => confirm.remove());
  confirm.querySelector('[data-outbox-yes]').addEventListener('click', async () => {
    await store('readwrite', (outbox) => outbox.delete(item.id));
    await paint();
  });
  card.append(confirm);
  confirm.querySelector('[data-outbox-no]').focus();
};

const cardOf = (item) => {
  const card = copyOf('item');
  const write = (selector, text) => {
    if (text) card.querySelector(selector).textContent = text;
  };
  write('[data-outbox-title]', item.title);
  write('[data-outbox-what]', item.detail);
  write('[data-outbox-when]', when(item.createdAt));
  const state = item.id === sendingId ? 'sending' : item.state;
  for (const line of card.querySelectorAll('[data-outbox-state]')) line.hidden = line.dataset.outboxState !== state;
  for (const message of item.messages ?? []) {
    const line = document.createElement('li');
    line.textContent = message;
    card.querySelector('[data-outbox-messages]').append(line);
  }
  card.querySelector('[data-outbox-correct]').href = `${item.action}#outbox-${item.id}`;
  card.querySelector('[data-outbox-retry]').addEventListener('click', async () => {
    await store('readwrite', (outbox) => outbox.put({ ...item, state: 'waiting', messages: [] }));
    await sendAlone();
  });
  card.querySelector('[data-outbox-discard]').addEventListener('click', () => askToDiscard(card, item));
  return card;
};

const paint = async () => {
  const kept = await own();
  paintBars(kept);
  const list = document.querySelector('[data-outbox-list]');
  if (!list) return;
  list.replaceChildren(...kept.map(cardOf));
  show('[data-outbox-empty]', kept.length === 0);
};

// The number of the item being corrected on this page, from its address.
const correcting = () => Number(/^#outbox-(\d+)$/.exec(location.hash)?.[1] ?? 0);

let sending = false;
const send = async () => {
  // Not while a change is being corrected: it would leave before the correction.
  if (sending || correcting() || !navigator.onLine) return;
  sending = true;
  let sent = 0;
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
    const session = await answer.json();
    // Another athlete's changes stay, unseen, until they sign in again.
    for (const item of waiting.filter((each) => each.athlete === session.athlete)) {
      sendingId = item.id;
      await paint();
      const fields = item.fields.filter(([name]) => name !== '__RequestVerificationToken');
      const response = await post(item.action, [...fields, ['__RequestVerificationToken', session.token]]);
      if (response.status === 204) {
        await store('readwrite', (outbox) => outbox.delete(item.id));
        sent += 1;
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
    document.dispatchEvent(new Event('chalker:unreachable'));
  } finally {
    sending = false;
    sendingId = null;
    if (sent > 0 && (await own()).length === 0) {
      allSent = true;
      setTimeout(() => {
        allSent = false;
        paint();
      }, 4000);
    }
    await paint();
  }
};

// One sender at a time, whatever the number of windows.
const sendAlone = () => (navigator.locks
  ? navigator.locks.request('chalker-outbox', { ifAvailable: true }, (lock) => (lock ? send() : null))
  : send());

const dismiss = () => document.querySelector('[data-outbox-queued]')?.remove();

// What the list says of an entry: the fields the form marks, each with its unit.
const detailOf = (form) => [...form.querySelectorAll('[data-outbox-detail]')]
  .filter((field) => (field.type !== 'radio' && field.type !== 'checkbox') || field.checked)
  .map((field) => {
    const value = field instanceof HTMLSelectElement ? field.selectedOptions[0]?.textContent.trim() : field.value.trim();
    return value ? `${value}${field.dataset.after ?? ''}` : '';
  })
  .filter(Boolean)
  .join(' · ');

const itemOf = (form, fields) => {
  const address = new URL(form.getAttribute('action') || location.href, location.href);
  return {
    athlete,
    action: address.pathname + address.search,
    title: form.dataset.outboxTitle,
    detail: detailOf(form),
    fields,
    createdAt: new Date().toISOString(),
    state: 'waiting',
  };
};

const say = (name, messages = []) => {
  dismiss();
  const notice = copyOf(name);
  for (const message of messages) {
    const line = document.createElement('p');
    line.textContent = message;
    notice.querySelector('.alert-body').append(line);
  }
  document.querySelector('main').prepend(notice);
  notice.scrollIntoView({ block: 'nearest' });
};

const fill = (form, fields) => {
  const values = new Map();
  for (const [name, value] of fields) values.set(name, [...(values.get(name) ?? []), value]);
  for (const field of form.elements) {
    if (!field.name || field.name === '__RequestVerificationToken') continue;
    const given = values.get(field.name) ?? [];
    if (field.type === 'radio' || field.type === 'checkbox') field.checked = given.includes(field.value);
    else if (given.length > 0) field.value = given.shift();
  }
};

for (const form of document.querySelectorAll('form[data-outbox]')) {
  const operation = document.createElement('input');
  operation.type = 'hidden';
  operation.name = 'Operation';
  operation.defaultValue = crypto.randomUUID();
  form.append(operation);

  // The item of the outbox this form corrects, if it was opened from the list.
  let corrected = null;
  const load = async () => {
    corrected = (await own()).find((item) => item.id === correcting()) ?? null;
    if (!corrected) {
      history.replaceState(null, '', location.pathname + location.search);
      return;
    }
    fill(form, corrected.fields);
    if (corrected.messages?.length) say('refused', corrected.messages);
  };
  if (correcting()) load();

  const keep = async (fields) => {
    const item = itemOf(form, fields);
    if (corrected) {
      await store('readwrite', (outbox) => outbox.put({ ...item, id: corrected.id, createdAt: corrected.createdAt }));
      corrected = null;
      history.replaceState(null, '', location.pathname + location.search);
    } else {
      await store('readwrite', (outbox) => outbox.add(item));
    }
    navigator.storage?.persist?.().catch(() => {});
    form.reset();
    // The next entry of this form is another operation.
    operation.value = operation.defaultValue = crypto.randomUUID();
    say('queued');
    await paint();
  };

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
        if (corrected) await store('readwrite', (outbox) => outbox.delete(corrected.id));
        location.assign(response.headers.get('Chalker-Location') ?? '/');
      } else if (!response || response.status === 401 || UNREACHABLE.includes(response.status)) {
        await keep(fields);
        if (response?.status === 401) show('[data-outbox-signin]', true);
        else document.dispatchEvent(new Event('chalker:unreachable'));
      } else if (corrected && response.status === 422) {
        const messages = messagesOf(await response.text());
        await store('readwrite', (outbox) => outbox.put({ ...corrected, fields, detail: detailOf(form), state: 'refused', messages }));
        say('refused', messages);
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
document.addEventListener('chalker:offline', paint);
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'visible') paint().then(sendAlone);
});
setInterval(sendAlone, 30000);
// Once every script has run: the offline bar is then in place.
window.addEventListener('DOMContentLoaded', () => paint().then(() => (document.body.dataset.kept ? null : sendAlone())));

window.chalkerOutbox = { count };
