// The entry of Chalker's first-party scripts (architecture rules 3 and 4), loaded after the others: it wires up
// what they declare, and holds what belongs to every page. The scripts make forms react sooner: every page works
// without them, except for notifications (ADR 0027) and opening without a network (ADR 0025), and the server checks
// everything again on submit. They hold no text. The other scripts are session-form.js, movement-picker.js,
// wheel.js, steps.js, skills.js, sessions.js, offline.js, account.js, run.js, the outbox, outbox.js, and the service worker, /sw.js. They are
// classic scripts that share one global scope: a name declared at the top of one is taken in all.

// A page that answered a form is `no-store` (ADR 0004): the browser keeps no copy and, going back, would ask to send
// the form again ("Confirm form resubmission"). Replacing the entry by itself makes it a plain GET of the address.
// It changes nothing on a page opened with GET.
history.replaceState(history.state, '', location.href);

// The action sheet (design system D53, ADR 0063): « Prévoir » on the PR board is a link to a page with its choices,
// which this opens in a native modal dialog instead.
const wireSheet = (root) => {
  const sheet = root.querySelector('[data-sheet]');
  if (typeof sheet?.showModal !== 'function') return;
  const opener = root.querySelector('[data-sheet-open]');
  opener.addEventListener('click', (event) => {
    // A click that asks for a new tab or window keeps the link.
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    sheet.showModal();
    sheet.querySelector('a.row')?.focus();
  });
  sheet.addEventListener('click', (event) => {
    // A tap on the backdrop is a click on the dialog itself.
    if (event.target === sheet || event.target.closest('[data-sheet-close]')) sheet.close();
  });
  sheet.addEventListener('close', () => opener.focus());
};
// Back from a row, the browser may show the page as it was left: without the sheet.
window.addEventListener('pagehide', () => document.querySelector('[data-sheet][open]')?.close());

// Wires up the conveniences below in a page, or in a region just put in it.
const enhance = (root) => {
  requireFilled(root);
  showTotals(root);
  summariseLines(root);
  followSums(root);
  followDate();
  filterAsYouType(root);
  wireSkillsetPicker(root);
  wireTileArrows(root);
  nameLevels(root);
  limitPicks(root);
  wirePrPicker(root);
  wireSheet(root);
};

if (!window.htmx) {
  enhance(document);
} else {
  // htmx calls this for the page once loaded, then for every region it swaps in.
  htmx.onLoad(enhance);

  // A form htmx sends replaces only itself, so the page keeps its scroll position (ADR 0002). The button that
  // was pressed shows the busy state and cannot be pressed twice. After the swap the focus goes to the error
  // summary when saving was refused; otherwise to what the button acted on, named by its data-return (#80), such
  // as the part it moved or the movements of the part whose picker it closed, or else back to the same button.
  let pressed = null;

  document.addEventListener('htmx:beforeRequest', (event) => {
    const button = event.detail.requestConfig?.triggeringEvent?.submitter;
    pressed = button ? { name: button.name, value: button.value, back: button.dataset.return } : null;
    if (button) {
      button.classList.add('is-busy');
      button.disabled = true;
    }
  });

  document.addEventListener('htmx:afterSettle', (event) => {
    const region = event.detail.elt;
    if (!(region instanceof Element)) {
      return;
    }
    const summary = region.querySelector('.error-summary');
    const back = pressed?.back ? document.getElementById(pressed.back) : null;
    if (summary) {
      summary.focus();
    } else if (back) {
      // The page stays where it is while part of the target is on screen; a whole section, such as a part's movements,
      // would otherwise be scrolled back to its top. Focusing scrolls to a target the swap left off screen.
      const { top, bottom } = back.getBoundingClientRect();
      back.focus({ preventScroll: bottom > 0 && top < window.innerHeight });
    } else if (pressed?.name) {
      const button = region.querySelector(`button[name="${CSS.escape(pressed.name)}"][value="${CSS.escape(pressed.value)}"]`);
      if (button && !button.disabled) {
        button.focus({ preventScroll: true });
      }
    }
    pressed = null;
  });

  // A signed-out browser gets 401 (ADR 0002): reloading the page starts the sign-in. Any other failure posts the
  // form the plain way, so that the athlete sees what the server answers.
  const fail = (event) => {
    const form = event.detail.elt;
    if (event.detail.xhr?.status === 401) {
      window.location.assign(window.location.href);
      return;
    }
    if (!(form instanceof HTMLFormElement)) {
      return;
    }
    const button = form.querySelector('button.is-busy');
    if (event.detail.xhr?.getResponseHeader(READ_ONLY)) {
      button?.classList.remove('is-busy');
      if (button) button.disabled = false;
      showReadOnly(event.detail.xhr.responseText);
      return;
    }
    if (button?.name) {
      const field = document.createElement('input');
      field.type = 'hidden';
      field.name = button.name;
      field.value = button.value;
      form.append(field);
    }
    // submit() sends the form without the submit event, so htmx does not take it over again.
    form.submit();
  };
  document.addEventListener('htmx:responseError', fail);
  document.addEventListener('htmx:sendError', fail);
}

// The tabs of « Haltéro » (#991, ADR 0063) are links to pages: a tap brings the page and shows its content in place of
// this one, without a step in the history. In every other case the link is followed: a copy kept on the phone, an answer
// that is late or is not the page (offline, signed out, moved), another athlete, or a new release of the scripts and styles.
{
  const PATIENT = 2000;
  const files = (page) => [...page.querySelectorAll('head script[src], head link[rel="stylesheet"]')]
    .map((file) => file.getAttribute('src') ?? file.getAttribute('href')).join();
  let asked = null;

  const bring = async (url) => {
    const response = await fetch(url, { headers: { 'HX-Request': 'true' }, redirect: 'manual', cache: 'no-store', signal: AbortSignal.timeout(PATIENT) });
    if (!response.ok) return null;
    const page = new DOMParser().parseFromString(await response.text(), 'text/html');
    return page.body.dataset.athlete === document.body.dataset.athlete && files(page) === files(document) ? page : null;
  };

  document.addEventListener('click', async (event) => {
    const control = event.target.closest?.('a, button');
    if (!control) return;
    // Whatever is tapped next takes the place of the tab still awaited.
    asked = null;
    if (!control.closest('[data-section-tabs]') || document.body.dataset.kept) return;
    // A click that asks for a new tab or window keeps the link.
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    asked = control;
    const page = await bring(control.href).catch(() => null);
    if (asked !== control) return;
    asked = null;
    if (!page) {
      location.assign(control.href);
      return;
    }
    const main = document.querySelector('main');
    main.replaceChildren(...page.querySelector('main').childNodes);
    document.title = page.title;
    history.replaceState(null, '', control.href);
    sessionStorage.setItem('lastPage', location.pathname);
    enhance(main);
    // offline.js and outbox.js: what cannot be written now, and what is not sent yet.
    document.dispatchEvent(new Event('chalker:changed'));
    paint().catch(() => {});
    main.querySelector('[data-section-tabs] [aria-current]').focus({ preventScroll: true });
    window.scrollTo(0, 0);
  });
}

// Bug report (#180): remembers the last page seen and, on the report form, sends it with a description of the device.
{
  const form = document.querySelector('form[data-bug-report]');
  if (form) {
    form.elements.From.value ||= sessionStorage.getItem('lastPage') ?? '';
    form.elements.Device.value = [
      `screen ${screen.width}x${screen.height} @${devicePixelRatio}`,
      `viewport ${innerWidth}x${innerHeight}`,
      matchMedia('(display-mode: standalone)').matches ? 'installed app' : 'browser tab',
      matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light',
      `language ${navigator.language}`,
      `time zone ${Intl.DateTimeFormat().resolvedOptions().timeZone}`,
    ].join(', ');
  } else if (!/^\/(profile|bug-report)(\/|$)/.test(location.pathname)) {
    sessionStorage.setItem('lastPage', location.pathname + location.search);
  }
}

// The banner of unsent sessions on the home page (#1004, ADR 0064 section 2): the outbox is in the phone's IndexedDB, so
// the banner is shown here, with its count, when it is not empty; « à corriger » when the server refused one.
{
  const banner = document.querySelector('[data-outbox-banner]');
  const outbox = window.chalkerOutbox;
  if (banner && outbox) {
    Promise.all([outbox.count(), outbox.refused()]).then(([count, refused]) => {
      if (!count) return;
      const title = banner.querySelector('[data-one]');
      const [one, many, shown] = refused ? [title.dataset.refusedOne, title.dataset.refusedMany, refused] : [title.dataset.one, title.dataset.many, count];
      title.textContent = shown === 1 ? one : many.replace('{0}', shown);
      banner.querySelector('[data-outbox-banner-text]').hidden = refused > 0;
      banner.hidden = false;
    }).catch(() => {});
  }
}

// The row of « À faire » on the home page (#1004, ADR 0064 section 2): « < » and « > » move one card, and the count says
// which card is at the left edge. Shown only while the row does not fit: from 50rem it is a grid, and the style sheet
// hides them too. Without the script the row is a list that wraps.
for (const section of document.querySelectorAll('[data-todo]')) {
  const nav = section.querySelector('[data-todo-nav]');
  const row = section.querySelector('.todo-row');
  if (!nav || !row) continue;
  const count = nav.querySelector('[data-todo-count]');
  const [previous, next] = ['-1', '1'].map((step) => nav.querySelector(`[data-todo-step="${step}"]`));
  const cards = [...row.children];
  const reach = () => row.scrollWidth - row.clientWidth;
  // Where each card snaps; the last ones cannot reach the left edge.
  const stops = () => cards.map((card) => Math.min(card.offsetLeft - cards[0].offsetLeft, reach()));
  const at = () => stops().findLastIndex((stop) => stop <= row.scrollLeft + 1);
  const sync = () => {
    const shown = Math.max(0, at());
    count.textContent = `${shown + 1} / ${cards.length}`;
    previous.setAttribute('aria-disabled', String(shown === 0));
    next.setAttribute('aria-disabled', String(shown === cards.length - 1));
  };
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  for (const arrow of [previous, next]) {
    arrow.addEventListener('click', () => {
      const left = stops()[Math.max(0, at()) + (arrow === next ? 1 : -1)];
      if (left !== undefined) row.scrollTo({ left, behavior: still.matches ? 'auto' : 'smooth' });
    });
  }
  row.addEventListener('scroll', sync, { passive: true });
  const measure = () => {
    nav.hidden = reach() <= 1;
    sync();
  };
  if ('ResizeObserver' in window) new ResizeObserver(measure).observe(row);
  else window.addEventListener('resize', measure);
  measure();
}
