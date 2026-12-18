// The skill pages: the level slider, the picks of a Renfo, the skillset picker of the tree and the skillset tiles of the
// home page; the arrows of those tiles serve the movement tiles of a session card too.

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

// Once as many tiles are ticked as data-max-picks allows (#368), the others cannot be ticked, until one is unticked.
// The server checks the same limit; without the script, it refuses the choice on submit.
const limitPicks = (root) => {
  for (const list of root.querySelectorAll('[data-max-picks]')) {
    const boxes = [...list.querySelectorAll('input[type=checkbox]')];
    const sync = () => {
      const full = boxes.filter((box) => box.checked).length >= Number(list.dataset.maxPicks);
      for (const box of boxes) {
        // A tile the server locks (a lift with no 1RM, #530) stays locked.
        box.disabled = (full && !box.checked) || box.dataset.locked === 'true';
      }
    };
    list.addEventListener('change', sync);
    // Going back to the page can restore boxes ticked earlier.
    window.addEventListener('pageshow', sync);
    sync();
  }
};

// The lift picker of a PR session (#546, ADR 0045). The server writes, on each tile, the ids of the lifts it interferes with
// (data-gene for the same movement or one it contains, data-gene-mod for a related movement) and, on each chosen card, the
// sentence for every other lift (data-why); this says it under the tiles and on the cards as lifts are ticked, shows the
// card of a ticked lift with its rep count and the load to beat, and filters the tiles by name or keyword, accents ignored.
// Nothing is reordered or removed. The limit of three is limitPicks'. Without the script the plan page warns instead.
const wirePrPicker = (root) => {
  for (const picker of root.querySelectorAll('[data-pr-picker]:not([data-wired])')) {
    picker.dataset.wired = '';
    const form = picker.closest('form');
    const text = picker.dataset;
    const boxes = [...picker.querySelectorAll('input[name="lift"]')];
    const list = form.querySelector('[data-chosen-list]');
    const search = form.querySelector('[data-lift-search]');
    const field = form.querySelector('[data-lift-filter]');
    const status = form.querySelector('[data-lift-status]');
    list.hidden = false;
    search.hidden = false;
    status.hidden = false;

    const update = () => {
      const chosen = boxes.filter((box) => box.checked);
      const say = (pattern, names) => format(pattern, names.length === 1 ? names[0] : format(text.textMany, names.length));
      const names = (box, ids) => chosen.filter((c) => c !== box && ids.split(' ').includes(c.value)).map((c) => c.dataset.name);
      for (const box of boxes) {
        const strong = names(box, box.dataset.gene);
        const moderate = names(box, box.dataset.geneMod);
        const warn = box.closest('label').querySelector('[data-warn]');
        warn.hidden = strong.length + moderate.length === 0;
        warn.lastElementChild.textContent = strong.length ? say(text.textStrong, strong) : moderate.length ? say(text.textModerate, moderate) : '';
        const card = form.querySelector(`[data-chosen="${box.value}"]`);
        card.hidden = !box.checked;
        const why = JSON.parse(card.dataset.why);
        const reasons = chosen.filter((c) => c !== box && why[c.value]).map((c) => why[c.value]);
        const line = card.querySelector('[data-warn-chosen]');
        line.hidden = reasons.length === 0;
        line.lastElementChild.textContent = reasons.join('. ');
      }
      list.querySelector('[data-count]').textContent = format(text.textCount, chosen.length);
    };

    const fold = (value) => value.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase();
    field.addEventListener('input', () => {
      const words = fold(field.value).split(/\s+/).filter(Boolean);
      let shown = 0;
      for (const family of picker.querySelectorAll('[data-family]')) {
        let any = false;
        for (const item of family.querySelectorAll('[data-keywords]')) {
          const hit = words.every((word) => fold(item.dataset.keywords).includes(word));
          item.hidden = !hit;
          any ||= hit;
          shown += hit ? 1 : 0;
        }
        family.hidden = !any;
      }
      status.textContent = words.length === 0 ? format(text.textAll, boxes.length)
        : shown === 0 ? text.textNone
          : format(shown === 1 ? text.textOne : text.textOther, shown);
    });
    field.addEventListener('keydown', (event) => {
      if (event.key === 'Enter') {
        event.preventDefault();
      }
    });

    form.addEventListener('change', (event) => {
      if (event.target.dataset.beat) {
        event.target.closest('[data-chosen]').querySelector('[data-beat-line]').textContent = event.target.dataset.beat;
      }
      update();
    });
    update();
  }
};

// The skillset picker of the tree shows three skillsets at a time and is swiped sideways, one skillset per step. This
// adds the arrows (a group per press) and the dots (lit for the skillsets in sight), keeps the row where the athlete
// left it from one skillset to the next (else opens it on the group of the skillset drawn), and moves it once on a
// device to show that it slides.
const wireSkillsetPicker = (root) => {
  for (const picker of root.querySelectorAll('[data-family-picker]')) {
    const row = picker.querySelector('.picker-row');
    const dots = picker.querySelector('.picker-dots');
    const arrows = [...picker.querySelectorAll('[data-step]')];
    const items = [...row.children];
    const lights = [...dots.querySelectorAll('i')];
    const reach = () => row.scrollWidth - row.clientWidth;
    // The last step is shorter than a skillset (the edge of the next one is gone), so the end is read on its own.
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
    // The athlete moving the row takes over from the hint, which would bring it back to its start.
    let hint = null;
    const stopHint = () => {
      clearTimeout(hint);
      row.classList.remove('is-hinting');
    };
    for (const event of ['pointerdown', 'wheel', 'focusin']) {
      row.addEventListener(event, stopHint, { passive: true });
    }

    // Wide screens show every skillset at once: no arrows and no dots there.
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
    // Each skillset is its own page: the position is kept in the tab. Storage can be refused (private browsing).
    const key = 'chalker.family-first';
    let kept = null;
    try {
      kept = sessionStorage.getItem(key);
    } catch {
      // Nothing to do without storage.
    }
    // A kept position that would hide the skillset drawn (reached by another link) is not used.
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
        const step = Number(arrow.dataset.step);
        const behavior = still.matches ? 'auto' : 'smooth';
        const hinting = row.classList.contains('is-hinting');
        stopHint();
        if (hinting) {
          // The hint starts from the first skillset: a press during it counts from there, not from where the row is.
          row.scrollTo({ left: step > 0 ? items[3].offsetLeft - items[0].offsetLeft : 0, behavior });
        } else {
          row.scrollBy({ left: step * row.clientWidth, behavior });
        }
      });
    }

    // Storage can be refused (private browsing): the hint is then skipped.
    try {
      if (!still.matches && reach() > 1 && row.scrollLeft < 1 && !localStorage.getItem('chalker.family-hint')) {
        localStorage.setItem('chalker.family-hint', '1');
        hint = setTimeout(() => {
          row.classList.add('is-hinting');
          row.scrollTo({ left: 48, behavior: 'smooth' });
          hint = setTimeout(() => {
            row.scrollTo({ left: 0, behavior: 'smooth' });
            hint = setTimeout(() => row.classList.remove('is-hinting'), 400);
          }, 450);
        }, 600);
      }
    } catch {
      // Nothing to do without storage.
    }
  }
};

// The skillset tiles of the home page (#335), the movement tiles of a session card (#450) and the tiles of an AMRAP's
// last round (#521) are swiped sideways on a phone. This adds an arrow on each side, one tile per press, dimmed when
// there is no tile that way; from three columns the style sheet hides those of the home page. With data-tile-nav="fit", the arrows show only while the row
// does not fit: it is measured without them, as they only make it narrower.
const wireTileArrows = (root) => {
  for (const nav of root.querySelectorAll('[data-tile-nav]')) {
    const row = nav.querySelector('ul');
    const [previous, next] = ['-1', '1'].map((step) => nav.querySelector(`[data-step="${step}"]`));
    const fit = nav.dataset.tileNav === 'fit';
    const reach = () => row.scrollWidth - row.clientWidth;
    // Where the last press is heading, so that a press during the glide moves one tile further.
    let aim = null;
    const sync = () => {
      if (aim !== null && Math.abs(row.scrollLeft - aim) < 1) {
        aim = null;
      }
      previous.setAttribute('aria-disabled', String(row.scrollLeft <= 1));
      next.setAttribute('aria-disabled', String(row.scrollLeft >= reach() - 1));
    };
    const show = () => {
      if (fit) {
        previous.hidden = next.hidden = true;
      }
      previous.hidden = next.hidden = fit && reach() <= 1;
      sync();
    };
    const still = matchMedia('(prefers-reduced-motion: reduce)');
    for (const arrow of [previous, next]) {
      arrow.addEventListener('click', () => {
        // Where each tile snaps; the last ones cannot reach the left edge.
        const items = [...row.children];
        const stops = items.map((item) => Math.min(item.offsetLeft - items[0].offsetLeft, reach()));
        const from = aim ?? row.scrollLeft;
        const left = arrow === next ? stops.find((stop) => stop > from + 1) : stops.findLast((stop) => stop < from - 1);
        if (left !== undefined) {
          aim = left;
          row.scrollTo({ left, behavior: still.matches ? 'auto' : 'smooth' });
        }
      });
    }
    // On a session card the tiles lie above the card's stretched link, so that a swipe on them scrolls the row (#679):
    // a tap on a tile opens the session by that link.
    const link = nav.closest('.card-link')?.querySelector('a.stretched');
    if (link) {
      row.addEventListener('click', () => link.click());
    }
    // A swipe, the wheel or the focus moving to a tile takes over from the arrows.
    for (const event of ['pointerdown', 'wheel', 'focusin']) {
      row.addEventListener(event, () => (aim = null), { passive: true });
    }
    row.addEventListener('scroll', sync, { passive: true });
    // A width change, a card opened or closed, or the figures drawn: the row is measured again.
    const measure = () => {
      aim = null;
      show();
    };
    if ('ResizeObserver' in window) {
      new ResizeObserver(measure).observe(fit ? nav : row);
    } else {
      window.addEventListener('resize', measure);
    }
    // A tile added, removed or hidden, as in the last round of an AMRAP (#521).
    if (fit) new MutationObserver(measure).observe(row, { childList: true, attributes: true, subtree: true, attributeFilter: ['hidden'] });
    show();
  }
};
