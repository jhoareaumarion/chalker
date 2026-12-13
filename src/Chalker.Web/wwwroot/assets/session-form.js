// The session form: what a field or a movement line shows before the form is sent.

const format = (text, ...values) => values.reduce((result, value, i) => result.replaceAll(`{${i}}`, value), text);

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

// Parts, lifts and Strength sets are added, moved and removed here, without the server (ADR 0025). The fields are
// numbered as the server reads them, so every change is followed by numbering everything again from what is shown.

const RENUMBERED = ['id', 'for', 'aria-describedby', 'aria-labelledby', 'data-return', 'data-total', 'data-requires', 'data-fallback'];

const renamed = (element, attribute, pattern, value) => {
  const now = element.getAttribute(attribute);
  if (now !== null) element.setAttribute(attribute, now.replace(pattern, value));
};

const relabel = (root, kind, number) => {
  for (const element of root.querySelectorAll(`[data-${kind}-label]`)) {
    element.setAttribute('aria-label', format(element.getAttribute(`data-${kind}-label`), number));
  }
};

const numberSets = (part, n) => {
  const groups = [...part.querySelectorAll('.lift-group')];
  const total = part.querySelectorAll('.lift-group tbody tr').length;
  let set = 0;
  groups.forEach((group, l) => {
    const k = l + 1;
    const suffix = l === 0 ? '' : String(k);
    const title = group.querySelector('h3');
    title.textContent = format(title.dataset.liftTitle, k);
    title.id = `p${n}-lift${suffix}-h`;
    group.setAttribute('aria-labelledby', title.id);
    group.querySelector('.part-tools').hidden = groups.length === 1;
    relabel(group.querySelector('.part-bar'), 'lift', k);
    const select = group.querySelector('select');
    select.name = select.name.replace(/\.Lifts\[\d+\]$/, `.Lifts[${l}]`);
    select.id = `p${n}-lift${suffix}`;
    group.querySelector('label').htmlFor = select.id;
    const rows = [...group.querySelectorAll('tbody tr')];
    rows.forEach((row, j) => {
      const s = set + 1;
      for (const element of row.querySelectorAll('[name], [id], [aria-describedby]')) {
        renamed(element, 'name', /\.Sets\[\d+\]/, `.Sets[${set}]`);
        renamed(element, 'id', /-s\d+-/, `-s${s}-`);
        renamed(element, 'aria-describedby', /-s\d+-/, `-s${s}-`);
      }
      row.querySelector('[data-lift-index]').value = String(l);
      row.querySelector('[data-set-number]').textContent = String(j + 1);
      relabel(row, 'set', j + 1);
      const warmup = row.querySelector('[data-set-text]');
      if (warmup) warmup.textContent = format(warmup.dataset.setText, j + 1);
      row.querySelector('[data-act="rmset"]').disabled = rows.length === 1;
      set += 1;
    });
    const addSet = group.querySelector('[data-act="addset"]');
    addSet.id = `p${n}-addset${suffix}`;
    addSet.disabled = total >= Number(addSet.dataset.max);
  });
  const hint = part.querySelector('[data-sets-hint]');
  if (hint) {
    hint.textContent = format(hint.dataset.setsHint, total);
    part.querySelector('[data-act="addlift"]').disabled = part.querySelector('[data-act="addset"]').disabled;
  }
};

const numberParts = (form) => {
  const parts = [...form.querySelectorAll(':scope > section.part')];
  parts.forEach((part, i) => {
    const n = i + 1;
    part.id = `partie-${n}`;
    for (const element of [part, ...part.querySelectorAll('*')]) {
      renamed(element, 'name', /^Parts\[\d+\]/, `Parts[${i}]`);
      for (const attribute of RENUMBERED) renamed(element, attribute, /\bp\d+(?=-)/g, `p${n}`);
      // The buttons of the movement lines still name their part to the server.
      if (element.name === 'Action') renamed(element, 'value', /^(mv-[a-z]+-)\d+/, `$1${n}`);
    }
    const title = part.querySelector('[data-part-title]');
    title.textContent = format(title.dataset.partTitle, n);
    relabel(part.querySelector(':scope > .part-bar'), 'part', n);
    part.querySelector('[data-act="up"]').disabled = i === 0;
    part.querySelector('[data-act="down"]').disabled = i === parts.length - 1;
    part.querySelector('[data-act="remove"]').disabled = parts.length === 1;
    numberSets(part, n);
    const times = part.querySelector('[data-times]');
    const count = timesOf(times);
    part.querySelector('[data-act="less"]').disabled = count === null || count <= 1;
    part.querySelector('[data-act="more"]').disabled = count !== null && count >= Number(times.dataset.max);
  });
  const add = form.querySelector('[data-act="add-part"]');
  add.disabled = parts.length >= Number(add.dataset.max);
  const hint = form.querySelector('[data-add-hint]');
  hint.textContent = add.disabled ? hint.dataset.full : format(hint.dataset.addHint, parts.length);
};

const timesOf = (input) => {
  const value = Number(input.value.trim());
  return /^\d+$/.test(input.value.trim()) && value >= 1 && value <= Number(input.dataset.max) ? value : null;
};

// The errors the server showed are about the form as it was sent.
const clearErrors = (form) => {
  for (const shown of form.querySelectorAll('.error-summary, .error-msg, .tag-error')) shown.remove();
  for (const field of form.querySelectorAll('[aria-invalid]')) field.removeAttribute('aria-invalid');
};

// Focus goes to what was acted on; the page stays where it is while that is on screen.
const goTo = (id) => {
  const target = document.getElementById(id);
  if (!target) return;
  const { top, bottom } = target.getBoundingClientRect();
  target.focus({ preventScroll: bottom > 0 && top < window.innerHeight });
};

// Each act changes what is shown and says where the focus goes, by a function read once everything is numbered.
const ACTS = {
  'add-part': (form) => {
    const part = form.querySelector('[data-part-template]').content.firstElementChild.cloneNode(true);
    for (const checked of part.querySelectorAll('input[checked]')) checked.dataset.wasChecked = '';
    form.querySelector('section.add-part').before(part);
    return { added: part, focus: () => part.querySelector('h2').id };
  },
  up: (form, part, n) => {
    part.previousElementSibling.before(part);
    return { focus: () => `p${Math.max(n - 1, 1)}-h` };
  },
  down: (form, part, n, count) => {
    part.nextElementSibling.after(part);
    return { focus: () => `p${Math.min(n + 1, count)}-h` };
  },
  remove: (form, part, n, count) => {
    part.remove();
    return { focus: () => (n < count ? `p${n}-h` : 'add-h') };
  },
  less: (form, part) => {
    const times = part.querySelector('[data-times]');
    times.value = String(Math.max(1, (timesOf(times) ?? 2) - 1));
    return { focus: () => times.id };
  },
  more: (form, part) => {
    const times = part.querySelector('[data-times]');
    times.value = String(Math.min(Number(times.dataset.max), (timesOf(times) ?? 0) + 1));
    return { focus: () => times.id };
  },
  // A new set repeats the last one of its lift (#43).
  addset: (form, part, n, count, button) => {
    const rows = button.closest('.lift-group').querySelector('tbody');
    const last = rows.lastElementChild;
    const row = last.cloneNode(true);
    row.querySelector('[data-set-reps]').value = last.querySelector('[data-set-reps]').value;
    row.querySelector('[data-set-load]').value = last.querySelector('[data-set-load]').value;
    for (const box of row.querySelectorAll('input[type="checkbox"]')) {
      box.checked = false;
      delete box.dataset.wasChecked;
    }
    rows.append(row);
    return { focus: () => button.id };
  },
  rmset: (form, part, n, count, button) => {
    const addSet = button.closest('.lift-group').querySelector('[data-act="addset"]');
    button.closest('tr').remove();
    return { focus: () => addSet.id };
  },
  addlift: (form, part, n, count, button) => {
    const template = form.querySelector('[data-part-template]').content;
    const lift = template.querySelector('.lift-group').cloneNode(true);
    const groups = part.querySelectorAll('.lift-group');
    // It comes with the numbers of the first part, which numbering replaces.
    for (const element of lift.querySelectorAll('[name]')) renamed(element, 'name', /^Parts\[\d+\]/, `Parts[${n - 1}]`);
    groups[groups.length - 1].after(lift);
    return { focus: () => button.id };
  },
  rmlift: (form, part, n, count, button) => {
    button.closest('.lift-group').remove();
    return { focus: () => `p${n}-addlift` };
  },
};

document.addEventListener('click', (event) => {
  const button = event.target.closest?.('button[data-act]');
  const act = button && ACTS[button.dataset.act];
  const form = button?.closest('form');
  if (!act || !form) return;
  const part = button.closest('section.part');
  const parts = [...form.querySelectorAll(':scope > section.part')];
  clearErrors(form);
  // Renumbering renames radios, and two of one name would lose one of their ticks: they are set again at the end.
  for (const ticked of form.querySelectorAll('input:checked')) ticked.dataset.wasChecked = '';
  const { added, focus } = act(form, part, parts.indexOf(part) + 1, parts.length, button);
  numberParts(form);
  for (const ticked of form.querySelectorAll('input[data-was-checked]')) {
    ticked.checked = true;
    delete ticked.dataset.wasChecked;
  }
  if (added) enhance(added);
  goTo(focus());
});

// The count typed decides what − and + can do.
document.addEventListener('input', (event) => {
  if (event.target.matches?.('[data-times]')) numberParts(event.target.closest('form'));
});
