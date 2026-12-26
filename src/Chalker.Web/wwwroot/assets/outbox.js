// The outbox (ADR 0025): a change that cannot reach the server is kept on the phone and sent later, exactly once.
// It holds no text: what it says is in the page, in templates or hidden. Forms marked data-outbox go through it.

const REPLAY = { 'Chalker-Replay': '1' };
// How long a post is waited for before its fields are kept instead.
const ANSWER_WITHIN = 8000;
const UNREACHABLE = [429, 500, 502, 503, 504];

// On the answer that refuses a change because the site is read only (#1139).
const READ_ONLY = 'Chalker-Read-Only';

// Such an answer leaves the form as it was typed, to be copied: only what the server says goes in, and the bar that every
// page has from then on.
const showReadOnly = (html) => {
  const answer = new DOMParser().parseFromString(html, 'text/html');
  const [bar, refusal] = ['bar', 'refusal'].map((name) => answer.querySelector(`[data-read-only-${name}]`));
  if (!document.querySelector('[data-read-only-bar]') && bar) document.querySelector('.topbar').before(bar);
  document.querySelector('[data-read-only-refusal]')?.remove();
  const title = document.querySelector('main .back-title, main h1');
  if (title) title.after(refusal);
  else document.querySelector('main').prepend(refusal);
  refusal.scrollIntoView({ block: 'center' });
};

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

const post = (action, fields, headers = {}) => fetch(action, {
  method: 'POST',
  headers: { ...REPLAY, ...headers },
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

// The server answered and did not apply the change: refused values, something gone, or changed since.
const NOT_APPLIED = [404, 409, 422];
const stateOf = (response) => (response.status === 409 ? 'conflict' : 'refused');

// The server's messages, taken from what it sends back, and for a conflict the field that would apply the change
// all the same (#200).
const said = async (response) => {
  if (response.status === 404) return { messages: [], mine: null };
  const answer = new DOMParser().parseFromString(await response.text(), 'text/html');
  const field = answer.querySelector('[data-field]');
  return {
    messages: [...answer.querySelectorAll('.error-msg')].map((message) => message.textContent.trim()),
    mine: field ? [field.dataset.field, field.dataset.value] : null,
  };
};

// Refused, changed since, or deleted since: only the last can be made again.
const notApplied = async (item, response) => {
  const { messages, mine } = await said(response);
  const state = response.status === 404 && item.recreate ? 'gone' : stateOf(response);
  return { ...item, state, messages, mine };
};

const withField = (fields, name, value) => [...fields.filter(([each]) => each !== name), [name, value]];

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

// The form of an entry that the site refused, opened to be read.
const asKept = (action) => `${action}${action.includes('?') ? '&' : '?'}kept=1`;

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
  // Sending a change in conflict, or one of something deleted, again would only find the same; so would any while the site is
  // read only, where the entry can still be seen.
  const { readOnly } = document.body.dataset;
  card.querySelector('[data-outbox-retry]').hidden = Boolean(readOnly) || state === 'conflict' || state === 'gone';
  card.querySelector('[data-outbox-correct]').hidden = state === 'gone';
  const sendAs = async (changes) => {
    await store('readwrite', (outbox) => outbox.put({ ...item, ...changes, state: 'waiting', messages: [] }));
    await sendAlone();
  };
  const keepMine = card.querySelector('[data-outbox-mine]');
  keepMine.hidden = Boolean(readOnly) || !(state === 'conflict' && item.mine);
  keepMine.addEventListener('click', () => sendAs({ fields: withField(item.fields, ...item.mine) }));
  const recreate = card.querySelector('[data-outbox-recreate]');
  recreate.hidden = Boolean(readOnly) || state !== 'gone';
  recreate.addEventListener('click', () => sendAs({
    action: item.recreate,
    recreate: null,
    // Made again, a locked skill was already confirmed.
    fields: withField(item.fields.filter(([name]) => name !== 'Version'), 'Confirmed', 'true'),
  }));
  for (const message of item.messages ?? []) {
    const line = document.createElement('li');
    line.textContent = message;
    card.querySelector('[data-outbox-messages]').append(line);
  }
  card.querySelector('[data-outbox-correct]').href = `${readOnly ? asKept(item.action) : item.action}#outbox-${item.id}`;
  card.querySelector('[data-outbox-retry]').addEventListener('click', async () => {
    await store('readwrite', (outbox) => outbox.put({ ...item, state: 'waiting', messages: [] }));
    await sendAlone();
  });
  card.querySelector('[data-outbox-discard]').addEventListener('click', () => askToDiscard(card, item));
  return card;
};

// What waits for this screen, such as the records on the PR board (#197).
const paintPending = (kept) => {
  for (const list of document.querySelectorAll('[data-outbox-pending]')) {
    const { outboxPending: kind, outboxPath: path, outboxMatch: match } = list.dataset;
    const [name, value] = match?.split('=') ?? [];
    const here = kept.filter((item) => item.kind === kind && (!path || item.action === path)
      && (!match || item.fields.some(([field, given]) => field === name && given === value)));
    list.hidden = here.length === 0;
    list.replaceChildren(...here.map((item) => {
      const card = copyOf('pending');
      if (item.title) card.querySelector('[data-outbox-title]').textContent = item.title;
      card.querySelector('[data-outbox-what]').textContent = item.detail;
      // A session not sent opens as it was typed.
      if ((item.snapshot || item.entry) && !document.body.dataset.readOnly) card.querySelector('a').href = `${item.action}#outbox-${item.id}`;
      return card;
    }));
  }
};

const paint = async () => {
  const kept = await own();
  paintBars(kept);
  paintPending(kept);
  const list = document.querySelector('[data-outbox-list]');
  if (!list) return;
  list.replaceChildren(...kept.map(cardOf));
  show('[data-outbox-empty]', kept.length === 0);
};

// A moment as a date and time field holds it, in the athlete's zone: "2026-12-18T18:30".
const localMinute = (zone, moment) => new Intl.DateTimeFormat('sv-SE', { timeZone: zone, dateStyle: 'short', timeStyle: 'short' })
  .format(moment).replace(' ', 'T');

// A copy was made on an earlier day, maybe: its date fields start at today, and the address chooses as it would
// on the server, such as /prs/new?lift=....
const refresh = (form) => {
  const today = new Date().toLocaleDateString('en-CA');
  for (const field of form.querySelectorAll('input[type="date"][max]')) {
    if (field.value === field.max) field.value = field.defaultValue = today;
    field.max = today;
  }
  const chosen = new Map([...new URLSearchParams(location.search)].map(([name, value]) => [name.toLowerCase(), value]));
  for (const select of form.querySelectorAll('select')) {
    const value = chosen.get(select.name.toLowerCase());
    if (value && [...select.options].some((option) => option.value === value)) select.value = value;
  }
  // The date and time of a new session: now, in the athlete's zone.
  for (const field of form.querySelectorAll('input[type="datetime-local"][data-zone]')) {
    const now = localMinute(field.dataset.zone, new Date());
    if (field.max) field.max = now;
    field.value = field.defaultValue = now;
  }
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
      const response = await post(item.action, [...fields, ['__RequestVerificationToken', session.token]], { 'Chalker-Queued': '1' });
      if (response.status === 204) {
        await store('readwrite', (outbox) => outbox.delete(item.id));
        sent += 1;
      } else if (NOT_APPLIED.includes(response.status)) {
        // Refused: kept with what the server says, and the next ones go on.
        const kept = await notApplied(item, response);
        await store('readwrite', (outbox) => outbox.put(kept));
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
    // The screen showed the change as not sent: it is the server's again.
    if (sent > 0 && document.querySelector('[data-outbox-pending]') && !document.querySelector(`${QUEUED} :focus`)) {
      location.reload();
    }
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
// A session is told by its date and the types of its parts but the rests between them (#747); a planned Renfo by its name, in place of its Renfo parts.
const sessionDetail = (form) => {
  const date = form.querySelector('input[name="Date"]').value;
  const checked = [...form.querySelectorAll('section.part input[type="radio"][name$=".Type"]:checked:not([value="rest"])')];
  const { renfoName } = form.dataset;
  const named = renfoName && checked.some((radio) => radio.value === 'accessory');
  const types = [
    ...(named ? [renfoName] : []),
    ...checked.filter((radio) => !named || radio.value !== 'accessory').map((radio) => radio.labels[0].textContent.trim()),
  ];
  return [date ? when(date) : '', types.join(' + ')].filter(Boolean).join(' · ');
};

const detailOf = (form) => (form.id === 'steps-form' ? flow.detail() : form.id === 'session-form' ? sessionDetail(form) : [...form.querySelectorAll('[data-outbox-detail]')]
  .filter((field) => (field.type !== 'radio' && field.type !== 'checkbox') || field.checked)
  .map((field) => {
    const value = field instanceof HTMLSelectElement ? field.selectedOptions[0]?.textContent.trim()
      : field.type === 'range' ? field.getAttribute('aria-valuetext') : field.value.trim();
    return value ? `${value}${field.dataset.after ?? ''}` : '';
  })
  .filter(Boolean)
  .join(' · '));

const itemOf = (form, fields) => {
  const address = new URL(form.getAttribute('action') || location.href, location.href);
  return {
    athlete,
    kind: form.dataset.outbox,
    action: address.pathname + address.search,
    title: form.dataset.outboxTitle,
    detail: detailOf(form),
    fields,
    createdAt: new Date().toISOString(),
    state: 'waiting',
    // A change of an entry that exists (#200), and where to make it again should it be deleted meanwhile.
    entry: Boolean(form.dataset.outboxEntry),
    recreate: form.dataset.outboxRecreate || null,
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
    // What the page itself sets, such as the level it showed, is kept as the page has it now.
    if (!field.name || (field.type === 'hidden' && field.name !== 'Operation')) continue;
    const given = values.get(field.name) ?? [];
    if (field.type === 'radio' || field.type === 'checkbox') field.checked = given.includes(field.value);
    else if (given.length > 0) field.value = given.shift();
  }
};

// Razor writes a data- attribute that has no value, empty: such a form is not one of the outbox.
const QUEUED = 'form[data-outbox]:not([data-outbox=""])';

const wired = new WeakSet();
// `drawn` is true for a form htmx has just put in place of another: it is newer than any draft.
const wire = (form, drawn) => {
  if (wired.has(form)) return;
  wired.add(form);
  const operation = document.createElement('input');
  operation.type = 'hidden';
  operation.name = 'Operation';
  operation.defaultValue = crypto.randomUUID();
  form.append(operation);
  const { kept: isCopy } = document.body.dataset;
  const entry = Boolean(form.dataset.outboxEntry);
  // The copy of a new entry starts at today; that of an existing one keeps its date.
  if (isCopy && !entry) refresh(form);
  const session = form.id === 'session-form';
  // « WOD libre » in steps holds its own entry and draft (steps.js, ADR 0053).
  const steps = form.id === 'steps-form';
  // The server's buttons of the session form stay with htmx; saving it goes through here instead.
  if (session) {
    form.addEventListener('htmx:beforeRequest', (event) => {
      if (event.detail.requestConfig?.triggeringEvent?.submitter?.name === 'Action') return;
      event.preventDefault();
      event.stopPropagation();
    });
  }

  // What was typed and not saved is taken up again (#199), once session-form.js, which does it, has run.
  let drafts = null;
  if (form.dataset.draft && !correcting()) {
    const start = () => { drafts = keepDraft(form, () => copyOf('draft'), drawn); };
    if (drawn) start();
    else window.addEventListener('DOMContentLoaded', start);
  }

  if (steps) window.addEventListener('DOMContentLoaded', () => { drafts = flow; });

  // The item of the outbox this form corrects, if it was opened from the list.
  let corrected = null;
  const load = async () => {
    const kept = await own();
    // Offline, the page of an entry whose change waits shows that change, not the entry as copied (#200).
    corrected = kept.find((item) => (correcting() ? item.id === correcting() : item.action === location.pathname)) ?? null;
    if (!corrected) {
      // Its state stays: the steps keep their place there.
      history.replaceState(history.state, '', location.pathname + location.search);
      return;
    }
    if (steps) flow.restore(corrected.snapshot);
    else if (corrected.snapshot) restore(form, corrected.snapshot);
    else fill(form, corrected.fields);
    // The change keeps the state of the entry it was made from.
    for (const [name, value] of corrected.fields) {
      if (name === 'Version') form.querySelector('input[name="Version"]').value = value;
    }
    if (corrected.messages?.length) say('refused', corrected.messages);
    // Only shown (#1139): nothing here sends it.
    if (document.body.dataset.keptEntry) for (const button of form.querySelectorAll('button[type="submit"], button:not([type])')) button.hidden = true;
  };
  // Not the forms of a card, which post to another address than the page's.
  const samePage = new URL(form.getAttribute('action') || location.href, location.href).pathname === location.pathname;
  if (correcting() || (isCopy && entry && samePage)) {
    // Once every script has run, as restoring a session needs session-form.js.
    window.addEventListener('DOMContentLoaded', load);
  }

  const keep = async (fields) => {
    const item = itemOf(form, fields);
    if (session) item.snapshot = snapshotOf(form);
    if (steps) item.snapshot = flow.snapshot();
    // A later entry of the same thing takes the place of the one not sent, such as the level of a skill.
    const earlier = corrected
      ?? (form.dataset.outboxReplace ? (await own()).find((each) => each.action === item.action) : null);
    if (earlier) {
      await store('readwrite', (outbox) => outbox.put({ ...item, id: earlier.id, createdAt: earlier.createdAt }));
      corrected = null;
      history.replaceState(null, '', location.pathname + location.search);
    } else {
      await store('readwrite', (outbox) => outbox.add(item));
    }
    // A delete takes the place of the changes of the same entry not sent.
    for (const dropped of (await own()).filter((each) => each.action === form.dataset.outboxDrops)) {
      await store('readwrite', (outbox) => outbox.delete(dropped.id));
    }
    navigator.storage?.persist?.().catch(() => {});
    if (form.dataset.outboxBack) {
      // Back where the entry is listed; the change is shown as not sent.
      drafts?.done();
      location.assign(form.dataset.outboxBack);
      return;
    }
    form.reset();
    // The next entry of this form is another operation.
    operation.value = operation.defaultValue = crypto.randomUUID();
    say('queued');
    await paint();
  };

  let busy = false;
  form.addEventListener('submit', async (event) => {
    if (session && event.submitter?.name === 'Action') return;
    event.preventDefault();
    if (busy) return;
    busy = true;
    dismiss();
    const fields = [...new FormData(form, event.submitter)];
    try {
      // A copy holds no token: what it enters is kept, then sent like the rest.
      const response = navigator.onLine && !isCopy ? await post(form.getAttribute('action') || location.href, fields).catch(() => null) : null;
      const unanswered = !response || response.status === 401 || UNREACHABLE.includes(response.status);
      // What the server would ask before applying is asked here when it cannot be asked: a locked skill.
      const lock = form.querySelector('template[data-outbox-lock]');
      if (lock && (unanswered || corrected) && !fields.some(([name]) => name === 'Confirmed')) {
        if (!form.querySelector('[data-outbox-lock-shown]')) lock.before(lock.content.cloneNode(true));
        form.querySelector('[data-outbox-lock-shown]').scrollIntoView({ block: 'nearest' });
        return;
      }
      // "Not yet" removes a saved level, which needs the server.
      if (unanswered && form.querySelector('input[type="range"][data-outbox-detail]')?.value === '0') {
        say('removal');
        return;
      }
      if (response?.status === 204) {
        if (corrected) await store('readwrite', (outbox) => outbox.delete(corrected.id));
        drafts?.done();
        const to = new URL(response.headers.get('Chalker-Location') ?? '/', location.href);
        // From the list back to the list: an address that only moves the anchor would not load the page again.
        const same = to.pathname === location.pathname && to.search === location.search;
        location.assign(to);
        if (same) location.reload();
      } else if (response?.headers.has(READ_ONLY)) {
        showReadOnly(await response.text());
      } else if (unanswered && form.dataset.outboxNever === 'yes') {
        // A proposal is never queued (ADR 0025): its draft stays, and the page says there is no network.
        if (response?.status === 401) show('[data-outbox-signin]', true);
        else document.dispatchEvent(new Event('chalker:unreachable'));
      } else if (unanswered) {
        await keep(fields);
        form.querySelector('[data-outbox-lock-shown]')?.remove();
        if (response?.status === 401) show('[data-outbox-signin]', true);
        else if (isCopy) sendAlone();
        else document.dispatchEvent(new Event('chalker:unreachable'));
      } else if (corrected && NOT_APPLIED.includes(response.status)) {
        const kept = await notApplied({ ...corrected, fields, detail: detailOf(form) }, response);
        await store('readwrite', (outbox) => outbox.put(kept));
        say('refused', kept.messages);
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
};

for (const form of document.querySelectorAll(QUEUED)) wire(form, false);
// Replacing or drawing a movement is a round trip, which swaps the session form for a new one (#199).
document.addEventListener('htmx:afterSettle', () => {
  for (const form of document.querySelectorAll(QUEUED)) wire(form, true);
});

// A copy is about to be replaced by the page itself, which sends: leaving now would cut the post short and keep the
// lock a moment.
const sendIfStaying = () => (document.body.dataset.kept ? null : sendAlone());
window.addEventListener('online', sendIfStaying);
document.addEventListener('chalker:online', sendIfStaying);
document.addEventListener('chalker:offline', paint);
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState === 'visible') paint().then(sendAlone);
});
setInterval(sendAlone, 30000);
// Once every script has run: the offline bar is then in place.
window.addEventListener('DOMContentLoaded', () => paint().then(sendIfStaying));

// The home page's banner (#1004) says « à corriger » for the entries the server did not apply, as the bar above does.
const refusedCount = async () => (await own()).filter((item) => item.state !== 'waiting').length;

window.chalkerOutbox = { count, refused: refusedCount };
