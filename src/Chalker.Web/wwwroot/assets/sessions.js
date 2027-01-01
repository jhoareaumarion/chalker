// The sessions list and its calendar.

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
    // First: a month with fewer weeks makes the page shorter, which moves it when it is at its end.
    mark(card.dataset.date);
    scrollToItem(card);
    held = window.scrollY;
    followed = inView();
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
        // The figures of the cards it brings (#402): the symbols the page lacks join its own.
        const figures = document.querySelector('[data-figure-defs]');
        for (const symbol of page.querySelectorAll('[data-figure-defs] symbol')) {
          if (figures && !figures.querySelector(`#${symbol.id}`)) {
            figures.append(document.importNode(symbol, true));
          }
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
            // The arrows of its movement tiles (#450), now that it can be measured.
            wireTileArrows(here);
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
    card.querySelector('a.stretched')?.focus({ preventScroll: true });
  };

  document.addEventListener('click', (event) => {
    if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
      return;
    }
    const target = event.target.closest?.('[data-session], [data-step], [data-cal-view], [data-more]');
    if (!target) {
      return;
    }
    // Other arrows of the page, such as the movement tiles of a card (#555), are not the calendar's.
    if ((target.dataset.step || target.dataset.calView) && !calendar.contains(target)) {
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

// « Quel WOD ? » (#704, ADR 0052): the photo rows need the script, which shows them (ADR 0041).
const wirePhotoRows = () => {
  const rows = document.querySelector('[data-photo-rows]');
  if (!rows) {
    return;
  }
  rows.hidden = false;

  // The photo rows send their form as soon as a file is chosen (#425), after reducing the photo (#491): the longest
  // side is at most the size set by the server and the photo is a JPEG, so that far fewer bytes are sent and read. The
  // original is never sent; if the browser cannot reduce it, the server does. While the photo is read, the row says so.
  const reduce = async (file, maxSide) => {
    try {
      const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
      const scale = Math.min(1, maxSide / Math.max(bitmap.width, bitmap.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.round(bitmap.width * scale);
      canvas.height = Math.round(bitmap.height * scale);
      canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height);
      bitmap.close?.();
      const blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.85));
      return blob ? new File([blob], 'board.jpg', { type: 'image/jpeg' }) : file;
    } catch {
      return file;
    }
  };

  for (const input of rows.querySelectorAll('input[type="file"]')) {
    input.addEventListener('change', async () => {
      if (input.files.length === 0) {
        return;
      }
      const form = input.form;
      const row = input.closest('label.row');
      row.classList.add('is-busy');
      row.querySelector('[data-hint]').textContent = form.dataset.reading;
      rows.setAttribute('aria-busy', 'true');
      const file = await reduce(input.files[0], Number(form.dataset.maxSide) || 1600);
      if (file !== input.files[0]) {
        const files = new DataTransfer();
        files.items.add(file);
        input.files = files.files;
      }
      form.submit();
      // Only now are the inputs disabled: a disabled file input is not sent.
      for (const other of rows.querySelectorAll('input[type="file"]')) {
        if (other !== input) {
          other.disabled = true;
        }
      }
    });
  }

  // Reading needs the network: offline, the photo rows say so and do nothing.
  const offline = (off) => {
    for (const row of rows.querySelectorAll('label.row')) {
      const hint = row.querySelector('[data-hint]');
      if (off) row.setAttribute('aria-disabled', 'true');
      else row.removeAttribute('aria-disabled');
      row.querySelector('input').disabled = off;
      hint.textContent = off ? hint.dataset.offline : hint.dataset.hint;
    }
  };
  document.addEventListener('chalker:offline', () => offline(true));
  document.addEventListener('chalker:online', () => offline(false));
};
wirePhotoRows();

// The catalogue of benchmarks (#601, ADR 0047): the search field keeps the benchmarks whose name or movements contain what is
// typed, as soon as a character is typed, with no button. The text is folded as the server folds it (MovementChoices.SearchKey):
// lower case, no accents, hyphens or spaces. Without the script the field is a GET form sent with Enter.
const wireBenchmarks = () => {
  const page = document.querySelector('[data-benchmarks]');
  if (!page) {
    return;
  }

  const fold = (text) => text.normalize('NFD').replace(/[̀-ͯ\s-]/g, '').toLowerCase();
  const form = page.querySelector('[data-benchmark-filter]');
  const input = form.querySelector('input');
  const status = page.querySelector('[data-filter-status]');
  const empty = page.querySelector('[data-filter-empty]');
  const fill = (template, values) => template.replace(/\{(\d)\}/g, (_, i) => values[Number(i)]);
  const apply = () => {
    const typed = input.value.trim();
    const key = fold(typed);
    let shown = 0;
    for (const group of page.querySelectorAll('[data-filter-group]')) {
      let any = false;
      for (const row of group.querySelectorAll('[data-search]')) {
        const match = row.dataset.search.includes(key);
        row.hidden = !match;
        any ||= match;
        shown += match ? 1 : 0;
      }
      group.hidden = !any;
    }
    const total = Number(status.dataset.total);
    status.hidden = typed === '';
    const template = shown === 0 ? status.dataset.zero : shown === 1 ? status.dataset.one : status.dataset.other;
    status.querySelector('[data-status-text]').textContent = fill(template, [shown, total, typed]);
    empty.hidden = shown > 0;
    const text = empty.querySelector('[data-text]');
    text.textContent = fill(text.dataset.text, [typed]);
  };
  input.addEventListener('input', apply);
  // The filter is live: Enter has nothing more to send.
  form.addEventListener('submit', (event) => event.preventDefault());
  apply();

  document.addEventListener('click', (event) => {
    if (event.target.closest?.('[data-filter-status] a, [data-filter-empty] a')) {
      event.preventDefault();
      input.value = '';
      apply();
      input.focus();
    }
  });
};
wireBenchmarks();

// The version step, when the athlete has not chosen « Homme » or « Femme » yet (#624, #601): the cards show the loads of the
// choice as soon as it is made. Without the script they appear in the form.
const wireBenchmarkVersions = () => {
  const form = document.querySelector('[data-benchmark-versions]');
  form?.addEventListener('change', (event) => {
    if (event.target.matches('input[name="Sex"]')) {
      for (const text of form.querySelectorAll('[data-version-text]')) {
        text.textContent = event.target.value === 'men' ? text.dataset.men : text.dataset.women;
      }
    }
  });
};
wireBenchmarkVersions();

// Profil (#677, #707): « Homme » or « Femme » is saved as soon as it is chosen; there is no button. The page comes back from
// the save, so the focus is put back on the choice for the next arrow key. A choice touched before this script ran
// differs from defaultChecked: it is saved at start. The form has autocomplete="off", so that no browser restores an
// old choice on a back or a reload: it would be saved as if touched. The save redirects with ?sexSaved, which is not saved again.
const wireSexSave = () => {
  const form = document.querySelector('[data-sex-save]');
  if (!form) return;
  const choices = [...form.querySelectorAll('input[name="Sex"]')];
  form.addEventListener('change', (event) => {
    if (event.target.matches('input[name="Sex"]')) form.requestSubmit();
  });
  if (new URLSearchParams(location.search).has('sexSaved')) {
    form.querySelector('input[name="Sex"]:checked')?.focus();
  } else if (choices.some((input) => input.checked && !input.defaultChecked)) {
    form.requestSubmit();
  }
};
wireSexSave();

// « Ton poids avec tes PR » on « Poids » (#890): saved as soon as chosen, as « Sexe » above. The form names its field in
// data-choice-save and the parameter of its redirect in data-choice-saved.
const wireChoiceSave = () => {
  for (const form of document.querySelectorAll('[data-choice-save]')) {
    const name = form.dataset.choiceSave;
    const choices = [...form.querySelectorAll(`input[name="${name}"]`)];
    form.addEventListener('change', (event) => {
      if (event.target.matches(`input[name="${name}"]`)) form.requestSubmit();
    });
    if (new URLSearchParams(location.search).has(form.dataset.choiceSaved)) {
      form.querySelector(`input[name="${name}"]:checked`)?.focus();
    } else if (choices.some((input) => input.checked && !input.defaultChecked)) {
      form.requestSubmit();
    }
  }
};
wireChoiceSave();

// The anchor bar of « Tendances » (#899, #911): the link of the section in view is the current one. Without this,
// the bar is plain links to the sections. The bar sticks at the top, so a section is "in view" once it crosses the
// line just under it.
const wireAnchorBar = () => {
  const bar = document.querySelector('[data-anchor-bar]');
  if (!bar || !('IntersectionObserver' in window)) return;
  const links = [...bar.querySelectorAll('a[href^="#"]')];
  const targets = links.map((link) => document.getElementById(link.getAttribute('href').slice(1)));
  if (targets.some((target) => !target)) return;
  const current = (link) => links.forEach((other) => other.setAttribute('aria-current', String(other === link)));
  const choose = () => {
    // The last section that has started above the line, else the first.
    const line = bar.getBoundingClientRect().bottom + 1;
    const started = targets.filter((target) => target.getBoundingClientRect().top <= line + 16);
    // At the bottom of a short page the last section never reaches the line: it is the current one.
    const atEnd = innerHeight + scrollY >= document.documentElement.scrollHeight - 2;
    current(links[atEnd && scrollY > 0 ? links.length - 1 : Math.max(started.length - 1, 0)]);
  };
  const observer = new IntersectionObserver(choose, { rootMargin: `-${Math.ceil(bar.getBoundingClientRect().bottom)}px 0px 0px 0px`, threshold: [0, 1] });
  targets.forEach((target) => observer.observe(target));
  choose();
};
wireAnchorBar();

// The tabs of a done session's page (#1027): one part at a time, from the top of the page. All are already there, so a
// tap fetches nothing, offline included; it adds no step to the history, and the address keeps the tab. Without this,
// the bar is plain links to the three parts.
const wireSessionTabs = () => {
  const bar = document.querySelector('[data-session-tabs]');
  if (!bar) return;
  const links = [...bar.querySelectorAll('a[href^="#"]')];
  const show = (current) => {
    for (const link of links) {
      document.getElementById(link.hash.slice(1)).hidden = link !== current;
      if (link === current) link.setAttribute('aria-current', 'true');
      else link.removeAttribute('aria-current');
    }
  };
  for (const link of links) {
    link.addEventListener('click', (event) => {
      // A click that asks for a new tab or window keeps the link.
      if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      show(link);
      history.replaceState(history.state, '', link.hash);
      window.scrollTo(0, 0);
    });
  }
  const named = links.find((link) => link.hash === location.hash);
  show(named ?? links[0]);
  // The browser jumps to the part named by the address, at the latest when the page has loaded.
  if (named) window.addEventListener('load', () => setTimeout(() => window.scrollTo(0, 0)));
};
wireSessionTabs();

// « Copier » on a done session's page (#1000): copies the text the server wrote in the page, so it works offline too.
// Without the script there is no button.
const wireShare = () => {
  const button = document.querySelector('[data-share]');
  if (!button) return;
  const fallback = document.querySelector('[data-share-fallback]');
  const field = fallback.querySelector('textarea');
  const template = document.querySelector('[data-share-done]');
  const status = document.querySelector('[data-share-status]');
  const icon = button.querySelector('use');
  const [copy, check] = [icon.getAttribute('href'), icon.getAttribute('href').replace('#i-copy', '#i-check')];
  let done;
  let timer;
  const show = (copied) => {
    done?.remove();
    done = copied ? template.content.firstElementChild.cloneNode(true) : null;
    if (done) template.after(done);
    status.textContent = copied ? status.dataset.text : '';
    icon.setAttribute('href', copied ? check : copy);
  };
  button.addEventListener('click', async () => {
    clearTimeout(timer);
    show(false);
    try {
      await navigator.clipboard.writeText(field.value);
    } catch {
      // Refused, or no clipboard at all: the text is shown selected, to copy by hand.
      fallback.hidden = false;
      field.focus();
      field.select();
      return;
    }
    fallback.hidden = true;
    show(true);
    timer = setTimeout(() => show(false), 4000);
  });
  button.hidden = false;
};
wireShare();
