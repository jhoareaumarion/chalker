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
