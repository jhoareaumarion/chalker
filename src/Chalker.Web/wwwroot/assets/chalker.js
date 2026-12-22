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

// Wires up the conveniences below in a page, or in the region htmx has just put in it.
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

// The action sheet (design system D53, ADR 0063): « Prévoir » on the PR board is a link to a page with its choices,
// which this opens in a native modal dialog instead.
{
  const sheet = document.querySelector('[data-sheet]');
  if (sheet && typeof sheet.showModal === 'function') {
    let opener = null;
    document.addEventListener('click', (event) => {
      const link = event.target.closest?.('[data-sheet-open]');
      // A click that asks for a new tab or window keeps the link.
      if (!link || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      opener = link;
      sheet.showModal();
      sheet.querySelector('a.row')?.focus();
    });
    sheet.addEventListener('click', (event) => {
      // A tap on the backdrop is a click on the dialog itself.
      if (event.target === sheet || event.target.closest('[data-sheet-close]')) {
        sheet.close();
      }
    });
    sheet.addEventListener('close', () => opener?.focus());
    // Back from a row, the browser may show the page as it was left: without the sheet.
    window.addEventListener('pagehide', () => sheet.close());
  }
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

// En attente on the home page (#611, ADR 0048): the outbox is in the phone's IndexedDB, so its line is shown here, with
// its count, when it is not empty; with nothing else waiting the block comes with it.
{
  const line = document.querySelector('[data-pending-outbox]');
  window.chalkerOutbox?.count().then((count) => {
    if (!line || !count) return;
    const link = line.querySelector('[data-one]');
    link.textContent = count === 1 ? link.dataset.one : link.dataset.many.replace('{0}', count);
    line.hidden = false;
    line.closest('[data-pending]').hidden = false;
  }).catch(() => {});
}
