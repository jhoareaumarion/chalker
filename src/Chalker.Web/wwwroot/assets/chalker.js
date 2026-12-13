// Chalker's one first-party script (architecture rules 3 and 4). It makes forms react sooner: every page works
// without it, except for notifications (ADR 0027) and opening without a network (ADR 0025), and the server checks everything again on submit. It holds no
// text. The other first-party scripts are the outbox, outbox.js, and the service worker, /sw.js.

// Wires up the conveniences below in a page, or in the region htmx has just put in it.
const enhance = (root) => {
  requireFilled(root);
  showTotals(root);
  filterAsYouType(root);
  wireFamilyPicker(root);
  foldLines(root);
  nameLevels(root);
};

// A level slider (#15) names the level under the thumb while it is dragged. The server sends the words of every
// position in data-words; without the script, the scale under the track is enough.
const nameLevels = (root) => {
  for (const range of root.querySelectorAll('input[type=range][data-words]')) {
    const output = range.form.querySelector(`output[for="${range.id}"]`);
    const words = range.dataset.words.split('|');
    const show = () => {
      output.value = words[range.value];
      range.setAttribute('aria-valuetext', words[range.value]);
    };
    range.addEventListener('input', show);
    // Going back to the page can restore a slider moved earlier.
    show();
  }
};

// The family picker of the tree shows three families at a time and is swiped sideways, one family per step. This
// adds the arrows (a group per press) and the dots (lit for the families in sight), keeps the row where the athlete
// left it from one family to the next (else opens it on the group of the family drawn), and moves it once on a
// device to show that it slides.
const wireFamilyPicker = (root) => {
  for (const picker of root.querySelectorAll('[data-family-picker]')) {
    const row = picker.querySelector('.picker-row');
    const dots = picker.querySelector('.picker-dots');
    const arrows = [...picker.querySelectorAll('[data-step]')];
    const items = [...row.children];
    const lights = [...dots.querySelectorAll('i')];
    const reach = () => row.scrollWidth - row.clientWidth;
    // The last step is shorter than a family (the edge of the next one is gone), so the end is read on its own.
    const firstInSight = () => (row.scrollLeft < reach() - 1 ? Math.round(row.scrollLeft / items[0].offsetWidth) : items.length - 3);
    const sync = () => {
      const max = reach();
      const before = row.scrollLeft > 1;
      const after = row.scrollLeft < max - 1;
      row.classList.toggle('more-before', before);
      row.classList.toggle('more-after', after);
      for (const arrow of arrows) {
        arrow.setAttribute('aria-disabled', String(!(Number(arrow.dataset.step) < 0 ? before : after)));
      }
      const first = firstInSight();
      lights.forEach((dot, i) => dot.classList.toggle('is-shown', i >= first && i < first + 3));
    };
    const still = matchMedia('(prefers-reduced-motion: reduce)');

    // Wide screens show every family at once: no arrows and no dots there.
    const fit = () => {
      const wide = matchMedia('(min-width: 50rem)').matches;
      dots.hidden = wide;
      for (const arrow of arrows) {
        arrow.hidden = wide;
      }
      sync();
    };
    fit();
    window.addEventListener('resize', fit);

    const current = items.findIndex((item) => item.querySelector('[aria-current]'));
    // Each family is its own page: the position is kept in the tab. Storage can be refused (private browsing).
    const key = 'chalker.family-first';
    let kept = null;
    try {
      kept = sessionStorage.getItem(key);
    } catch {
      // Nothing to do without storage.
    }
    // A kept position that would hide the family drawn (reached by another link) is not used.
    const inKept = kept !== null && current >= Number(kept) && current < Number(kept) + 3;
    const first = inKept ? Number(kept) : current - (current % 3);
    if (first > 0) {
      row.scrollLeft = items[first].offsetLeft - items[0].offsetLeft;
    }
    sync();
    row.addEventListener(
      'scroll',
      () => {
        sync();
        if (reach() > 1) {
          try {
            sessionStorage.setItem(key, String(firstInSight()));
          } catch {
            // Nothing to do without storage.
          }
        }
      },
      { passive: true },
    );
    for (const arrow of arrows) {
      arrow.addEventListener('click', () => {
        row.scrollBy({ left: Number(arrow.dataset.step) * row.clientWidth, behavior: still.matches ? 'auto' : 'smooth' });
      });
    }

    // Storage can be refused (private browsing): the hint is then skipped.
    try {
      if (!still.matches && reach() > 1 && row.scrollLeft < 1 && !localStorage.getItem('chalker.family-hint')) {
        localStorage.setItem('chalker.family-hint', '1');
        setTimeout(() => {
          row.classList.add('is-hinting');
          row.scrollTo({ left: 48, behavior: 'smooth' });
          setTimeout(() => {
            row.scrollTo({ left: 0, behavior: 'smooth' });
            setTimeout(() => row.classList.remove('is-hinting'), 400);
          }, 450);
        }, 600);
      }
    } catch {
      // Nothing to do without storage.
    }
  }
};

// The movement picker (#83) filters its movements while the athlete types, without a request. The server sends
// every movement with its search key in data-key and the texts in data-text-* attributes; this only hides rows,
// counts and fills in the {0}-style slots. Its own search button is hidden: Enter does nothing in the field.
const format = (text, ...values) => values.reduce((result, value, i) => result.replaceAll(`{${i}}`, value), text);
const searchKey = (text) => text.normalize('NFD').replace(/\p{Mn}/gu, '').replace(/[-\s]/g, '').toLowerCase();

const filterAsYouType = (root) => {
  for (const picker of root.querySelectorAll('[data-live-filter]')) {
    const field = picker.querySelector('input[type=search]');
    const count = picker.querySelector('[data-count]');
    const clear = picker.querySelector('[data-clear]');
    const missing = picker.querySelector(`#${CSS.escape(picker.id.replace(/-pick$/, '-new'))}`);
    const add = picker.querySelector('[data-add]');
    const addLabel = picker.querySelector('[data-add-label]');
    const hiddenTicks = picker.querySelector('[data-hidden-ticks]');
    const groups = [...picker.querySelectorAll('details.choice-group')];
    const boxes = [...picker.querySelectorAll('li[data-key] input[type=checkbox]:not(:disabled)')];
    const text = picker.dataset;
    if (!field || !count) {
      continue;
    }

    picker.querySelector('[data-search]')?.setAttribute('hidden', '');
    field.parentElement.querySelector('.hint[hidden]')?.removeAttribute('hidden');
    const canAdd = add ? !add.disabled : false;

    // The add button and the hint about ticked movements the search hides follow every tick.
    const showTicks = () => {
      const ticked = boxes.filter((box) => box.checked);
      const hidden = ticked.filter((box) => box.closest('li').hidden).map((box) => box.dataset.name);
      if (addLabel) {
        addLabel.textContent = ticked.length > 0 ? format(text.textAddCount, ticked.length) : text.textAdd;
      }
      if (add) {
        add.disabled = !canAdd || ticked.length === 0;
      }
      if (hiddenTicks) {
        hiddenTicks.hidden = hidden.length === 0;
        hiddenTicks.textContent = hidden.length === 1 ? format(text.textHiddenOne, hidden[0]) : format(text.textHiddenOther, hidden.length, hidden.join(', '));
      }
    };

    // The count is a live region: it is written once typing pauses, so that a screen reader reads it once.
    let announce = null;
    const filter = () => {
      const query = field.value.trim();
      const key = searchKey(query);
      let matches = 0;
      for (const group of groups) {
        let shown = 0;
        for (const row of group.querySelectorAll('li[data-key]')) {
          row.hidden = key !== '' && !row.dataset.key.includes(key);
          shown += row.hidden ? 0 : 1;
        }
        matches += shown;
        group.hidden = key !== '' && shown === 0;
        group.open = key !== '' && shown > 0;
        const badge = group.querySelector('.choice-group-count');
        if (badge) {
          badge.textContent = key === '' ? badge.dataset.all : String(shown);
        }
      }
      if (clear) {
        clear.hidden = key === '';
      }
      if (missing) {
        missing.hidden = key === '' || matches > 0;
        const name = missing.querySelector('input[type=text]');
        if (name && !missing.hidden) {
          name.value = query.charAt(0).toUpperCase() + query.slice(1);
        }
      }
      showTicks();
      clearTimeout(announce);
      announce = setTimeout(() => {
        count.textContent = key === '' ? text.textAll
          : matches === 0 ? format(text.textNone, query)
            : matches === 1 ? format(text.textOne, text.total, query)
              : format(text.textOther, matches, text.total, query);
      }, 500);
    };

    field.addEventListener('input', filter);
    field.addEventListener('keydown', (event) => {
      if (event.key === 'Enter') {
        event.preventDefault();
      }
    });
    clear?.addEventListener('click', (event) => {
      event.preventDefault();
      field.value = '';
      filter();
      field.focus();
    });
    for (const box of boxes) {
      box.addEventListener('change', showTicks);
    }
    showTicks();
  }
};

// A movement line of the session form (#173). Whether it is unfolded goes back to the server in its data-open
// field, so that a round trip keeps it; its summary follows what is typed, as LineSummary writes it.
const foldLines = (root) => {
  for (const list of root.querySelectorAll('[data-line-texts]')) {
    for (const line of list.querySelectorAll('.mv-item')) {
      const fold = line.querySelector('.mv-fold');
      const state = line.querySelector('[data-open]');
      const summary = line.querySelector('[data-summary]');
      fold.addEventListener('toggle', () => {
        state.value = String(fold.open);
      });
      const update = () => {
        summary.textContent = lineSummary(line, list.dataset);
      };
      fold.addEventListener('input', update);
      fold.addEventListener('change', update);
    }
  }
};

const lineSummary = (line, text) => {
  const rest = line.querySelector('[data-rest]');
  if (rest) {
    return rest.value;
  }
  const sets = [...line.querySelectorAll('.line-sets > li')].map((set) => {
    const unit = (set.querySelector('[data-unit]') ?? line.querySelector('.mv-unit [data-unit]'))?.value ?? '';
    const value = set.querySelector('.set-value input, .set-values input:checked')?.value.trim() ?? '';
    const pair = unit === 'kg' && (set.querySelector('[data-pair]') ?? line.querySelector('.mv-unit [data-pair]'))?.checked === true;
    return { reps: set.querySelector('.line-reps input')?.value.trim(), value, unit, pair };
  });

  const reps = sets.map((set) => set.reps);
  let counted = sets.length === 1 ? '' : format(text.textSets, sets.length);
  if (reps.every(Boolean)) {
    if (new Set(reps).size === 1) {
      counted = sets.length === 1 ? format(text.textReps, reps[0]) : `${sets.length} × ${reps[0]}`;
    } else if (sets.length <= 6) {
      counted = reps.join('-');
    }
  }

  const shown = (set, value) => `${set.pair ? '2 × ' : ''}${value} ${set.unit}`.trimEnd();
  const filled = sets.filter((set) => set.value !== '');
  const values = [...new Set(filled.map((set) => set.value))];
  const numbers = values.map((value) => (/^(\d+([.,]\d*)?|[.,]\d+)$/.test(value) ? Number(value.replace(',', '.')) : null));
  const oneUnit = new Set(filled.map((set) => `${set.unit} ${set.pair}`)).size === 1;
  let quantities = [...new Set(filled.map((set) => shown(set, set.value)))].join(' · ');
  if (values.length > 1 && oneUnit && numbers.every((number) => number !== null)) {
    const written = (number) => String(Math.round(number * 100) / 100).replace('.', ',');
    quantities = shown(filled[0], format(text.textRange, written(Math.min(...numbers)), written(Math.max(...numbers))));
  }

  return [counted, quantities].filter(Boolean).join(' · ');
};

// The sessions list and its calendar (#211, ADR 0030). The server draws every week and shows one; this moves between
// weeks and months, marks the day of the card in view, scrolls to a chosen day, and loads older sessions as the end
// of the list comes near. Without it, the arrows, the days and "the next 20" are links.
const wireSessions = () => {
  const calendar = document.querySelector('[data-calendar]');
  const list = document.querySelector('[data-session-list]');
  if (!calendar || !list) {
    return;
  }

  const weeks = [...calendar.querySelectorAll('[data-week]')];
  const periods = [...calendar.querySelectorAll('[data-period]')];
  const months = periods.map((label) => label.dataset.period).filter((period) => period.startsWith('m')).map((period) => period.slice(1));
  const days = new Map([...calendar.querySelectorAll('[data-date]')].map((day) => [day.dataset.date, day]));
  const touches = (week, month) => [...week.querySelectorAll('[data-date]')].some((day) => day.dataset.date.startsWith(month));
  // The month of a week is that of its Thursday.
  const monthOf = (week) => week.querySelectorAll('[data-date]')[3].dataset.date.slice(0, 7);

  let week = weeks.find((row) => !row.hidden) ?? weeks[0];
  let month = calendar.dataset.view === 'month'
    ? periods.find((label) => !label.hidden).dataset.period.slice(1)
    : monthOf(week);

  const render = () => {
    const monthly = calendar.dataset.view === 'month';
    for (const row of weeks) {
      row.hidden = monthly ? !touches(row, month) : row !== week;
    }
    for (const day of days.values()) {
      day.classList.toggle('is-out', monthly && !day.dataset.date.startsWith(month));
    }
    const period = monthly ? `m${month}` : `w${week.dataset.week}`;
    for (const label of periods) {
      label.hidden = label.dataset.period !== period;
    }
    for (const toggle of calendar.querySelectorAll('[data-cal-view]')) {
      toggle.hidden = toggle.dataset.calView === calendar.dataset.view;
    }
    const all = monthly ? months : weeks;
    const at = all.indexOf(monthly ? month : week);
    for (const arrow of calendar.querySelectorAll('[data-step]')) {
      const next = at + Number(arrow.dataset.step);
      arrow.setAttribute('aria-disabled', String(next < 0 || next >= all.length));
      // A link without an address is not focusable: the arrows stay in the tab order.
      arrow.setAttribute('href', '#');
    }
    // A card reached by a link or a scroll stops under the calendar, whatever its height.
    document.documentElement.style.setProperty('--cal-h', `${calendar.offsetHeight}px`);
  };

  let marked = null;
  const mark = (date) => {
    const day = days.get(date);
    if (!day) {
      return;
    }
    marked?.classList.remove('is-shown');
    marked = day;
    day.classList.add('is-shown');
    week = day.closest('[data-week]');
    month = date.slice(0, 7);
    render();
  };

  // The card in view is the first one that ends below the calendar.
  const inView = () => {
    const top = Math.max(calendar.getBoundingClientRect().bottom, 0) + 16;
    const cards = [...list.querySelectorAll('.session-fold')];
    return cards.find((card) => card.getBoundingClientRect().bottom > top) ?? cards.at(-1);
  };

  // The calendar follows only when another card comes into view, so that looking at other weeks with the arrows is
  // not undone at once. After a day is chosen, its mark holds until the athlete scrolls: a card near the end of the
  // list cannot reach the top.
  let followed = null;
  let held = null;
  let waiting = false;
  const follow = () => {
    waiting = false;
    if (held !== null && Math.abs(window.scrollY - held) < 2) {
      return;
    }
    held = null;
    const card = inView();
    if (card && card !== followed) {
      followed = card;
      mark(card.dataset.date);
    }
  };
  window.addEventListener(
    'scroll',
    () => {
      if (!waiting) {
        waiting = true;
        requestAnimationFrame(follow);
      }
    },
    { passive: true },
  );
  window.addEventListener('resize', render);

  const scrollToItem = (target) => {
    // The first card of a day is shown with the day that heads it.
    const before = target.previousElementSibling;
    const item = before?.classList.contains('day-sep') ? before : target;
    window.scrollTo({ top: item.getBoundingClientRect().top + window.scrollY - calendar.offsetHeight - 8, behavior: 'instant' });
  };

  const goTo = (card) => {
    scrollToItem(card);
    held = window.scrollY;
    followed = inView();
    mark(card.dataset.date);
  };

  // Older sessions come from the list's own page, asked for more rows: only the items the list lacks are added, so
  // that the cards already open stay open.
  let loading = null;
  const load = (address) => {
    loading ??= fetch(address)
      .then(async (response) => {
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        const fresh = page.querySelector('[data-session-list]');
        if (!response.ok || !fresh) {
          throw new Error(`${response.status}`);
        }
        const keyOf = (item) => item.id || item.dataset.when;
        const known = new Map([...list.children].map((item) => [keyOf(item), item]));
        let previous = null;
        for (const item of fresh.children) {
          let here = known.get(keyOf(item));
          if (!here) {
            here = document.importNode(item, true);
            if (previous) {
              previous.after(here);
            } else {
              list.prepend(here);
            }
          }
          previous = here;
        }

        const more = document.querySelector('[data-more]');
        const next = page.querySelector('[data-more]');
        if (more && next) {
          const link = document.importNode(next, true);
          more.replaceWith(link);
          watch(link);
        } else {
          more?.remove();
        }
        // Back and reload then show as many rows.
        const url = new URL(address, window.location.href);
        url.hash = '';
        history.replaceState(history.state, '', url);
      })
      .finally(() => {
        loading = null;
      });
    return loading;
  };

  // A failed load, such as after the sign-in expired, leaves the link: following it says why.
  const seen = 'IntersectionObserver' in window
    ? new IntersectionObserver(
      (entries, observer) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            observer.unobserve(entry.target);
            load(entry.target.href).catch(() => {});
          }
        }
      },
      { rootMargin: '0px 0px 400px 0px' },
    )
    : null;
  const watch = (link) => seen?.observe(link);

  const choose = async (day) => {
    const id = `session-${day.dataset.session}`;
    try {
      while (!document.getElementById(id) && loading) {
        await loading;
      }
      if (!document.getElementById(id)) {
        await load(day.href);
      }
    } catch {
      // The plain link shows what the server answers.
    }
    const card = document.getElementById(id);
    if (!card) {
      window.location.assign(day.href);
      return;
    }
    goTo(card);
    card.querySelector('summary')?.focus({ preventScroll: true });
  };

  document.addEventListener('click', (event) => {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
      return;
    }
    const target = event.target.closest?.('[data-session], [data-step], [data-cal-view], [data-more]');
    if (!target) {
      return;
    }
    event.preventDefault();
    if (target.dataset.session) {
      choose(target);
    } else if (target.dataset.calView) {
      calendar.dataset.view = target.dataset.calView;
      if (target.dataset.calView === 'month') {
        month = marked && week.contains(marked) ? marked.dataset.date.slice(0, 7) : monthOf(week);
      } else if (!touches(week, month)) {
        week = weeks.find((row) => touches(row, month)) ?? week;
      }
      render();
      calendar.querySelector('[data-cal-view]:not([hidden])').focus({ preventScroll: true });
    } else if (target.dataset.step) {
      const step = Number(target.dataset.step);
      if (calendar.dataset.view === 'month') {
        month = months[months.indexOf(month) + step] ?? month;
        if (!touches(week, month)) {
          week = weeks.find((row) => touches(row, month)) ?? week;
        }
      } else {
        week = weeks[weeks.indexOf(week) + step] ?? week;
        month = monthOf(week);
      }
      render();
    } else {
      load(target.href).catch(() => window.location.assign(target.href));
    }
  });

  render();
  // Read now: loading more rows rewrites the address.
  const { hash, search } = window.location;
  const more = document.querySelector('[data-more]');
  if (more) {
    watch(more);
  }

  // The list opens at today, below the plans of later dates, or at the card its address names. Back and reload keep
  // the place the browser restores.
  const opened = () => {
    const named = hash.startsWith('#session-') ? document.getElementById(hash.slice(1)) : null;
    const today = list.querySelector('[data-when]:not([data-when="Later"])');
    if (named) {
      goTo(named);
    } else if (today && !hash && !search && performance.getEntriesByType('navigation')[0]?.type === 'navigate') {
      scrollToItem(today);
    }
    follow();
  };
  if (document.readyState === 'complete') {
    opened();
  } else {
    window.addEventListener('load', opened, { once: true });
  }
};
wireSessions();

// Lets the app open without a network (ADR 0025). The same worker shows the notifications.
navigator.serviceWorker?.register('/sw.js').catch(() => {});

// Has the service worker copy the pages to the phone while a signed-in athlete uses the app (#193).
const keepPages = async () => {
  if (document.body.dataset.kept || !document.querySelector('.mainnav') || document.visibilityState !== 'visible') return;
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
  const writes = 'form[method="post"]:not([data-signout]):not([data-outbox]) button, a[href]';
  const writing = /\/(new|edit|delete|remove|plan)$|^\/bug-report/;
  let offline = false;
  let probing;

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
      } else if (writing.test(new URL(control.href).pathname) && new URL(control.href).pathname !== '/prs/new') {
        if (aside) control.setAttribute('aria-disabled', 'true');
        else control.removeAttribute('aria-disabled');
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

// The menu of a movement line closes on a tap elsewhere and on Escape.
const closeMenus = (except) => {
  for (const menu of document.querySelectorAll('.line-menu[open]')) {
    if (menu !== except) {
      menu.open = false;
    }
  }
};
document.addEventListener('click', (event) => closeMenus(event.target.closest?.('.line-menu')));
document.addEventListener('keydown', (event) => {
  const menu = event.key === 'Escape' ? event.target.closest?.('.line-menu[open]') : null;
  if (menu) {
    menu.open = false;
    menu.querySelector('summary').focus();
  }
});

// An option with data-requires="id1 id2" can be chosen only while one of those inputs is filled, such as
// "Cap atteint" and the time cap (#32). When the inputs are emptied, the option is cleared and the option named
// by data-fallback is chosen instead.
const requireFilled = (root) => {
  for (const option of root.querySelectorAll('input[data-requires]')) {
    const inputs = option.dataset.requires.split(' ').map((id) => document.getElementById(id)).filter(Boolean);
    const update = () => {
      const filled = inputs.some((input) => input.value.trim() !== '');
      option.disabled = !filled;
      if (!filled && option.checked) {
        option.checked = false;
        const fallback = document.getElementById(option.dataset.fallback);
        if (fallback) {
          fallback.checked = true;
        }
      }
    };
    for (const input of inputs) {
      input.addEventListener('input', update);
    }
    update();
  }
};

// An <output data-total="length-id count-id"> shows an EMOM's total duration as m:ss while the athlete types
// (#33). The server computes the same value on every round trip; "-" stands for a value it cannot compute.
const showTotals = (root) => {
  for (const output of root.querySelectorAll('output[data-total]')) {
    const [length, count] = output.dataset.total.split(' ').map((id) => document.getElementById(id));
    if (!length || !count) {
      continue;
    }
    const whole = (input, min, max) => {
      const text = input.value.trim();
      const value = Number(text);
      return /^\d+$/.test(text) && value >= min && value <= max ? value : null;
    };
    const update = () => {
      const seconds = whole(length, 10, 600);
      const intervals = whole(count, 1, 120);
      if (seconds === null || intervals === null) {
        output.value = '-';
        return;
      }
      const total = seconds * intervals;
      output.value = `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
    };
    length.addEventListener('input', update);
    count.addEventListener('input', update);
  }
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
  } else if (!['/profile', '/bug-report'].includes(location.pathname)) {
    sessionStorage.setItem('lastPage', location.pathname + location.search);
  }
}

// Notifications (ADR 0027). The profile holds the texts and the forms; this asks the browser, then posts them.
// The subscription of this device, if it has one.
const deviceSubscription = async () => {
  const registration = await navigator.serviceWorker?.getRegistration();
  return (await registration?.pushManager?.getSubscription()) ?? null;
};

{
  const section = document.querySelector('[data-push]');
  if (section) {
    const subscribe = section.querySelector('[data-push-subscribe]');
    const unsubscribe = section.querySelector('[data-push-unsubscribe]');
    const show = (state) => {
      for (const text of section.querySelectorAll('[data-push-state]')) {
        text.hidden = text.dataset.pushState !== state;
      }
      subscribe.hidden = !(state === 'off' || state === 'failed');
      unsubscribe.hidden = state !== 'on';
      const test = document.querySelector('[data-push-test]');
      if (test) {
        test.hidden = state !== 'on';
      }
      section.hidden = false;
    };

    // On means: allowed, subscribed here, and known to the server as this athlete's.
    const current = async () => {
      if (!('serviceWorker' in navigator) || !('PushManager' in window) || !('Notification' in window)) {
        return 'unsupported';
      }
      if (Notification.permission === 'denied') {
        return 'denied';
      }
      const subscription = await deviceSubscription();
      const known = [...section.querySelectorAll('[data-push-endpoint]')].map((item) => item.dataset.pushEndpoint);
      return Notification.permission === 'granted' && known.includes(subscription?.endpoint) ? 'on' : 'off';
    };
    current().then(show, () => show('failed'));

    subscribe.addEventListener('submit', async (event) => {
      event.preventDefault();
      try {
        // Asked first: the browser only allows it straight after the press.
        if ((await Notification.requestPermission()) !== 'granted') {
          show(Notification.permission === 'denied' ? 'denied' : 'off');
          return;
        }
        await navigator.serviceWorker.register('/sw.js');
        const registration = await navigator.serviceWorker.ready;
        // A fresh subscription each time, so a phone that changed hands stops receiving for its former athlete.
        const previous = await registration.pushManager.getSubscription();
        await previous?.unsubscribe();
        const key = atob(section.dataset.publicKey.replaceAll('-', '+').replaceAll('_', '/'));
        const subscription = await registration.pushManager.subscribe({
          userVisibleOnly: true,
          applicationServerKey: Uint8Array.from(key, (character) => character.charCodeAt(0)),
        });
        const { endpoint, keys } = subscription.toJSON();
        subscribe.elements.endpoint.value = endpoint;
        subscribe.elements.p256dh.value = keys.p256dh;
        subscribe.elements.auth.value = keys.auth;
        subscribe.elements.replaces.value = previous?.endpoint ?? '';
        subscribe.submit();
      } catch {
        show('failed');
      }
    });

    unsubscribe.addEventListener('submit', async (event) => {
      event.preventDefault();
      const subscription = await deviceSubscription();
      unsubscribe.elements.endpoint.value = subscription?.endpoint ?? '';
      await subscription?.unsubscribe();
      unsubscribe.submit();
    });
  }

  // Signing out needs the server. It erases the pages kept on the phone (#192), also turns this device's
  // notifications off, and never waits long for that.
  for (const form of document.querySelectorAll('form[data-signout]')) {
    // A live region only here: on every page, it would be the first one a reader or a test finds.
    form.querySelector('[data-signout-offline]').setAttribute('role', 'alert');
    // Changes not yet sent are lost by signing out: it is said first, and can be cancelled (#195).
    const warn = () => {
      if (form.querySelector('[data-signout-unsent]')) return;
      form.append(form.querySelector('[data-signout-unsent-template]').content.cloneNode(true));
      const warning = form.querySelector('[data-signout-unsent]');
      warning.querySelector('[data-signout-cancel]').addEventListener('click', () => warning.remove());
    };
    form.addEventListener('submit', async (event) => {
      event.preventDefault();
      const anyway = event.submitter?.hasAttribute('data-signout-anyway');
      if (!anyway && (await window.chalkerOutbox?.count().catch(() => 0)) > 0) {
        warn();
        return;
      }
      const offline = form.querySelector('[data-signout-offline]');
      offline.hidden = true;
      try {
        // A public page the service worker does not answer for: it says whether the server can be reached.
        await fetch('/offline', { cache: 'no-store', signal: AbortSignal.timeout(5000) });
      } catch {
        offline.hidden = false;
        return;
      }
      const forget = async () => {
        const subscription = await deviceSubscription();
        if (subscription) {
          const field = document.createElement('input');
          field.type = 'hidden';
          field.name = 'pushEndpoint';
          field.value = subscription.endpoint;
          form.append(field);
          await subscription.unsubscribe();
        }
      };
      try {
        // The server's Clear-Site-Data says the same; this covers a browser that ignores it.
        await window.caches?.delete('chalker-pages');
        window.indexedDB?.deleteDatabase('chalker');
        await Promise.race([forget(), new Promise((done) => setTimeout(done, 2000))]);
      } finally {
        form.submit();
      }
    });
  }
}
