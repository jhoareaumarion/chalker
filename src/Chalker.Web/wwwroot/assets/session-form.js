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

// An <output data-total="length-id count-id"> shows an EMOM's total duration as m:ss: when the page or a region of it
// is shown, then while the athlete types (#33, #283). The script is the only place that computes it; "-" stands for a
// value it cannot compute.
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
    update();
  }
};

// A movement line of the session form (#173). Whether it is unfolded goes back to the server in its data-open
// field, so that a round trip keeps it; its summary is written by this script, when shown and while typing (#283). Listened on the
// document: lines are also added by this script.
document.addEventListener('toggle', (event) => {
  if (event.target.matches?.('.mv-fold')) event.target.closest('.mv-item').querySelector('[data-open]').value = String(event.target.open);
}, true);

const summarise = (line) => {
  const list = line.closest('[data-line-texts]');
  const summary = line.querySelector('[data-summary]');
  const written = lineSummary(line, list.dataset);
  const { hold, holdChoose, holdProposed, holdEstimated } = line.dataset;
  if (!hold) {
    summary.textContent = written;
    return;
  }

  // A loaded hold (#714): its load, then the time to hold; « ≈ » while the load is the one estimated from another lift.
  const values = [...line.querySelectorAll('.line-sets > li')].map((set) => set.querySelector('.set-value input, .set-values input:checked')?.value.trim() ?? '');
  const asProposed = holdProposed !== undefined && values.every((value) => value === holdProposed);
  const hint = line.querySelector('[data-hold-hint]');
  if (hint) hint.hidden = !asProposed;
  if (values.some((value) => value === '')) {
    const choose = document.createElement('strong');
    choose.textContent = holdChoose;
    summary.replaceChildren(choose, ` · ${hold}`);
  } else {
    summary.textContent = `${asProposed && holdEstimated ? '≈ ' : ''}${written} · ${hold}`;
  }
};

// Writes the summary of every movement line of a page, or of a region htmx has just put in it (#283): the server
// leaves them empty, the script is the only place that writes them.
const summariseLines = (root) => {
  for (const line of root.querySelectorAll('.mv-item')) {
    if (line.querySelector('[data-summary]') && line.closest('[data-line-texts]')) summarise(line);
  }
};

for (const type of ['input', 'change']) {
  document.addEventListener(type, (event) => {
    const fold = event.target.closest?.('.mv-fold');
    if (fold) summarise(fold.closest('.mv-item'));
  });
}

const lineSummary = (line, text) => {
  // #561: a rest line lists the durations of its sets.
  if (line.querySelector('[data-rest]')) {
    return [...line.querySelectorAll('[data-rest]')].map((rest) => rest.value.trim()).filter(Boolean).join(' · ');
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

  // How long it lasts in an EMOM done in turn (#743).
  return [line.querySelector('[data-interval]')?.value.trim(), counted, quantities].filter(Boolean).join(' · ');
};

// An EMOM's result (#520) starts as the sum of the sets of its movement lines, times the part's count, and follows it
// while the lines change, as long as it is blank or still that sum; a result typed otherwise stays. A result that
// differs from the sum shows the note under it, which does not stop saving. The server computes the same sum
// (PartMovement.Count): a set counts its calories, metres or seconds, minutes as seconds, rounded down, else its reps.
const COUNTED = { cal: 1, m: 1, s: 1, min: 60 };

// What a set counts and in which unit: '' for reps, seconds for minutes (#521).
const setCounted = (line, set) => {
  const unit = (set.querySelector('[data-unit]') ?? line.querySelector('.mv-unit [data-unit]'))?.value ?? '';
  const value = set.querySelector('.set-value input, .set-values input:checked')?.value.trim() ?? '';
  if (unit in COUNTED && /^\d{1,6}([.,]\d{1,2})?$/.test(value)) {
    // In hundredths, so that 1,15 min is 69 s and not 68.
    const hundredths = Math.round(Number(value.replace(',', '.')) * 100);
    if (hundredths > 0 && hundredths <= 9999999) return { count: Math.floor((hundredths * COUNTED[unit]) / 100), unit: unit === 'min' ? 's' : unit };
  }
  const reps = set.querySelector('.line-reps input')?.value.trim() ?? '';
  return { count: /^\d+$/.test(reps) && Number(reps) >= 1 && Number(reps) <= 999 ? Number(reps) : 0, unit: '' };
};

const setCount = (line, set) => setCounted(line, set).count;

// What each set of a line counts, leaving out those that count nothing: none for a rest line (#684), nor
// for the buy-in of an AMRAP, which is not in its rounds (#750).
const isBuyIn = (line) => Boolean(line?.querySelector(':scope > [data-buy-in]'));
// The block of rounds of a line, for a For Time or a Renfo that has some (#744, #746).
const blockOf = (line) => line?.querySelector(':scope > [data-block]')?.value;
const setCounts = (line) => (line.querySelector('[data-rest]') || isBuyIn(line) ? [] : [...line.querySelectorAll('.line-sets > li')].map((set) => setCount(line, set)).filter((c) => c > 0));

// The rounds an AMRAP's lines make and what each line counts in a round (#684, as SessionInput.RoundCounts): when every
// line that counts has at least two sets, the rounds are the fewest sets and a line counts its last set; else the rounds
// are typed (null) and a line counts the sum of its sets (#521). Its unit is that of its first set.
const roundCounts = (lines) => {
  const sets = lines.map(setCounts);
  const counting = sets.filter((s) => s.length > 0);
  const bySet = counting.length > 0 && counting.every((s) => s.length >= 2);
  return {
    rounds: bySet ? Math.min(...counting.map((s) => s.length)) : null,
    counts: sets.map((s) => (bySet ? (s.at(-1) ?? 0) : s.reduce((sum, c) => sum + c, 0))),
    units: lines.map((line) => {
      const first = line.querySelector('.line-sets > li');
      return first && !line.querySelector('[data-rest]') ? setCounted(line, first).unit : '';
    }),
  };
};

const sumOfSets = (part) => {
  let sum = 0;
  for (const line of part.querySelectorAll('.mv-item')) {
    if (line.querySelector('[data-rest]')) continue;
    for (const set of line.querySelectorAll('.line-sets > li')) sum += setCount(line, set);
  }
  const times = part.querySelector('[data-times]');
  return sum * ((times && timesOf(times)) ?? 1);
};

// `typing` is true while the result itself is typed: it is then only compared, never replaced.
const followSum = (part, typing) => {
  const input = part.querySelector('input[data-sum]');
  const note = part.querySelector('[data-note-one]');
  if (!input || !note) return;
  const sum = sumOfSets(part);
  const value = input.value.trim();
  if (!typing && (value === '' || value === input.dataset.sum)) input.value = sum > 0 && sum <= 99999 ? String(sum) : '';
  input.dataset.sum = String(sum);
  const typed = /^\d+$/.test(input.value.trim()) ? Number(input.value.trim()) : null;
  const differs = sum > 0 && typed !== null && typed !== sum;
  note.hidden = !differs;
  note.querySelector('span').textContent = differs ? format(sum === 1 ? note.dataset.noteOne : note.dataset.noteOther, sum) : '';
  const described = (input.getAttribute('aria-describedby') ?? '').split(' ').filter((id) => id && id !== note.id);
  if (differs) described.push(note.id);
  if (described.length) input.setAttribute('aria-describedby', described.join(' '));
  else input.removeAttribute('aria-describedby');
};

// An AMRAP's last round (#521): one tile per movement line, in the order of the lines, out of what the line counts in
// one round (not times the part's count); a line that counts nothing, such as a rest, has its tile hidden. A tile goes
// with its line when the line moves or goes; a new or duplicated line gets a new tile. The extra reps are the sum of the
// tiles, 0 on "Tour complet", whose tiles the style sheet hides; a part with no tile keeps its extra reps typed. The
// server checks the same (SessionInput), and draws the tiles in the order of the lines it is sent.
const tileOf = new WeakMap();
const paired = new WeakSet();

const newTile = (line) => {
  const tile = document.querySelector('template[data-tile-template]').content.firstElementChild.cloneNode(true);
  tile.querySelector('.tile-name').textContent = line.dataset.name;
  tile.querySelector('use').setAttribute('href', `#fig-${line.dataset.figure ?? 'neutral'}`);
  return tile;
};

const followRound = (part) => {
  const list = part.querySelector('[data-tiles]');
  const rounds = part.querySelector('input[name$=".Rounds"]');
  if (!list || !rounds) return;
  const lines = [...part.querySelectorAll('[data-line-texts] > .mv-item')];
  // The tiles the server drew are those of its lines, in order.
  if (!paired.has(list)) {
    [...list.children].forEach((tile, i) => lines[i] && tileOf.set(lines[i], tile));
    paired.add(list);
  }
  const used = new Set();
  const tiles = lines.map((line) => {
    let tile = tileOf.get(line);
    if (!tile || used.has(tile)) {
      tile = newTile(line);
      tileOf.set(line, tile);
    }
    used.add(tile);
    return tile;
  });
  // Put back only when the order changed, so that a tile being typed in keeps the focus.
  if (tiles.length !== list.children.length || tiles.some((tile, i) => list.children[i] !== tile)) list.replaceChildren(...tiles);

  const prefix = rounds.name.replace(/\.Rounds$/, '');
  const p = rounds.id.replace(/-rounds$/, '');
  let sum = 0;
  let tiled = false;
  const { rounds: setRounds, counts, units } = roundCounts(lines);
  tiles.forEach((tile, i) => {
    const input = tile.querySelector('input');
    const of = tile.querySelector('.tile-entry .unit');
    input.name = `${prefix}.LastRound[${i}]`;
    input.id = `${p}-lr${i + 1}`;
    of.id = `${input.id}-of`;
    tile.querySelector('label').htmlFor = input.id;
    input.setAttribute('aria-describedby', [of.id, ...(document.getElementById(`${input.id}-err`) ? [`${input.id}-err`] : [])].join(' '));
    // A figure missing from the page, as in a draft taken up, is the neutral one.
    const use = tile.querySelector('use');
    if (!document.getElementById(use.getAttribute('href').slice(1))) use.setAttribute('href', '#fig-neutral');
    const count = counts[i];
    const unit = units[i];
    tile.hidden = count === 0;
    of.textContent = format(list.dataset.of, unit ? `${count} ${unit}` : count);
    const value = input.value.trim();
    if (count > 0) {
      tiled = true;
      if (/^\d{1,5}$/.test(value)) sum += Number(value);
    }
  });
  const block = part.querySelector('[data-last-round]');
  const full = block.querySelector('input[value="full"]').checked;
  // One total, typed (ADR 0053): offered only to a part saved with one.
  const typed = !tiled || block.querySelector('input[value="total"]')?.checked === true;
  block.hidden = !tiled;
  const extra = part.querySelector('[data-extra]');
  extra.hidden = typed;
  extra.value = String(full ? 0 : sum);
  part.querySelector('[data-typed-extra]').hidden = !typed;
  // #684: the rounds are computed from the sets, or typed.
  const roundsOut = part.querySelector('[data-rounds]');
  roundsOut.hidden = setRounds === null;
  roundsOut.value = String(setRounds ?? 0);
  part.querySelector('[data-typed-rounds]').hidden = setRounds !== null;
};

const followSums = (root) => {
  for (const part of root.matches?.('section.part') ? [root] : root.querySelectorAll('section.part')) {
    followSum(part, false);
    followRound(part);
  }
};

for (const type of ['input', 'change']) {
  document.addEventListener(type, (event) => {
    const part = event.target.closest?.('section.part');
    if (part) {
      followSum(part, event.target.matches('input[data-sum]'));
      followRound(part);
    }
  });
}
document.addEventListener('chalker:changed', () => followSums(document));

// #791: an EMOM has no count to show, so it does not take the one typed for another type; one saved with a count keeps it.
document.addEventListener('change', (event) => {
  if (!event.target.matches?.('.seg-types .t-emom')) return;
  const times = event.target.closest('section.part').querySelector('[data-times]');
  times.value = event.target.defaultChecked ? times.defaultValue : '1';
  numberParts(event.target.closest('form'));
  followSums(event.target.closest('form'));
});

// #601: a part started from a benchmark stops being it when its type changes (the server drops the mark on saving); the
// part says so at once and shows the mark again if the type is put back.
document.addEventListener('change', (event) => {
  const box = event.target.closest?.('section.part')?.querySelector('[data-benchmark]');
  if (box && event.target.matches('.seg-types input[type="radio"]')) {
    const same = event.target.value === box.dataset.benchmark;
    box.querySelector('[data-benchmark-mark]').hidden = !same;
    box.querySelector('[data-benchmark-dropped]').hidden = same;
  }
});

// The form of a new session follows its date (ADR 0052): a date to come hides the score and the RPE, which a plan has
// not, and the button reads « Planifier »; a past date shows them again as typed. The server judges the same on saving.
// "Now" is the server's time, in the athlete's zone, so that both agree when the clock of the phone is wrong; a copy
// kept on the phone has only that clock.
const clockGaps = new WeakMap();
const isAhead = (form) => {
  const date = form.querySelector('input[data-now]');
  if (!clockGaps.has(date)) clockGaps.set(date, document.body.dataset.kept ? 0 : Date.parse(date.dataset.now) - Date.now());
  return date.value.slice(0, 16) > localMinute(date.dataset.zone, Date.now() + clockGaps.get(date));
};

const followedForm = () => document.querySelector('#session-form input[data-now]:not([data-now=""])')?.form ?? null;

const typeOf = (part) => part.querySelector('.seg-types input:checked')?.value;

// A score is typed under the rules of the server (SessionInput.TypedTooEarly): a 0 is none, nor is an EMOM's sum of sets.
const hasScore = (part) => {
  const given = (names) => names.flatMap((name) => [...part.querySelectorAll(`input[name*=".${name}"]`)].map((input) => input.value.trim()));
  switch (typeOf(part)) {
    case 'amrap': return given(['Rounds', 'ExtraReps', 'LastRound[']).some((value) => value.replace(/^0+/, '') !== '');
    case 'for_time': return given(['TimeMin', 'TimeSec', 'RepsMissing', 'RepsAtCap']).some((value) => value !== '');
    case 'emom': {
      const total = part.querySelector('input[name$=".TotalReps"]');
      return total.value.trim() !== '' && total.value.trim() !== total.dataset.sum;
    }
    default: return false;
  }
};

const followDate = () => {
  const form = followedForm();
  if (!form) return;
  const ahead = isAhead(form);
  for (const element of form.querySelectorAll('[data-when]')) element.hidden = (element.dataset.when === 'ahead') !== ahead;
  const parts = [...form.querySelectorAll('section.part')];
  const rated = Boolean(form.querySelector('input[name="Rpe"]:checked')?.value);
  const notice = form.querySelector('[data-unsaved-result]');
  notice.hidden = !(ahead && (rated || parts.some(hasScore)));
  const scored = parts.some((part) => ['amrap', 'for_time', 'emom'].includes(typeOf(part)));
  notice.querySelector('p').textContent = notice.hidden ? '' : scored ? notice.dataset.score : notice.dataset.rpe;
};
for (const type of ['input', 'change']) {
  document.addEventListener(type, (event) => {
    if (event.target.form && event.target.form === followedForm()) followDate();
  });
}
document.addEventListener('chalker:changed', followDate);

// What is hidden stays in the page and is left out of what is saved. A round trip that only redraws the form
// (data-return buttons, named Action) carries it, so that it comes back.
let saving = false;
document.addEventListener('submit', (event) => {
  saving = event.submitter?.name !== 'Action';
  followDate();
}, true);
document.addEventListener('formdata', (event) => {
  const form = event.target;
  if (!saving || form !== followedForm() || !isAhead(form)) return;
  for (const field of form.querySelectorAll('[data-when="past"] [name]')) event.formData.delete(field.name);
});

// « Renfo libre » without a network: the copy of the form is the same for every address, which says the type.
if (document.body.dataset.kept && followedForm() && new URLSearchParams(location.search).get('type') === 'accessory') {
  const form = followedForm();
  const eyebrow = form.querySelector('[data-renfo-eyebrow]');
  form.querySelector('#p1-t-accessory').checked = true;
  eyebrow.textContent = eyebrow.dataset.renfoEyebrow;
  form.querySelector('.back-title a').href = eyebrow.dataset.renfoBack;
}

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

const hidden = (name, value, field) => {
  const input = document.createElement('input');
  input.type = 'hidden';
  input.name = name;
  input.value = value;
  input.dataset.f = field;
  return input;
};

const FIELDS = { reps: 'Reps', value: 'Value', original: 'Original', unit: 'Unit', pair: 'Pair', warmup: 'Warmup', xvalue: 'ExtraValue', xunit: 'ExtraUnit', xpair: 'ExtraPair' };

// The lines of a part: the server reads the first set of a line in Reps and Qty, the others in MoreSets, each
// naming its line.
const numberLines = (part, p, n) => {
  const list = part.querySelector('[data-line-texts]');
  if (!list) return;
  const lines = [...list.children];
  const prefix = `Parts[${p}]`;
  let quantity = 0;
  let more = 0;
  let timed = 0;
  // A line added to a part with blocks is in the last one; a block left without a line is dropped on saving (#744).
  const blocks = part.querySelector('[data-blocks]');
  for (const line of blocks ? lines.filter((one) => blockOf(one) === undefined) : []) {
    const block = hidden('', String(blocks.children.length - 1), 'block');
    block.dataset.block = '';
    line.append(block);
    const tag = document.createElement('span');
    tag.className = 'tag if-blocked';
    tag.textContent = format(blocks.dataset.blockText, blocks.children.length);
    line.querySelector('.mv-head').append(tag);
  }
  [...(blocks?.children ?? [])].forEach((field, b) => { field.hidden = !lines.some((line) => blockOf(line) === String(b)); });
  lines.forEach((line, i) => {
    const m = i + 1;
    const { name } = line.dataset;
    for (const element of [line, ...line.querySelectorAll('*')]) {
      for (const attribute of ['id', 'for', 'aria-describedby', 'data-return']) renamed(element, attribute, /-mv\d+/g, `-mv${m}`);
      if (element.name === 'Action') renamed(element, 'value', /^(mv-(?:edit|random)-\d+-)\d+$/, `$1${m}`);
    }
    line.querySelector(':scope > [data-f="movement"]').name = `${prefix}.Movements[${i}]`;
    line.querySelector(':scope > [data-open]').name = `${prefix}.Open[${i}]`;
    // The buy-in stays before the rounds (#750).
    const buyIn = line.querySelector(':scope > [data-buy-in]');
    if (buyIn) buyIn.value = String(i);
    if (blocks) line.querySelector(':scope > [data-block]').name = `${prefix}.BlockOf[${i}]`;
    // The duration of a movement in an EMOM (#743).
    const interval = line.querySelector('[data-interval]');
    if (interval) {
      const named = line.querySelector('[data-interval-line]');
      interval.name = `${prefix}.Intervals[${timed}].Value`;
      named.name = `${prefix}.Intervals[${timed}].Line`;
      named.value = String(i);
      timed += 1;
    }
    line.querySelector('[data-act="mv-up"]').disabled = i === 0 || isBuyIn(line) !== isBuyIn(lines[i - 1]) || blockOf(line) !== blockOf(lines[i - 1]);
    line.querySelector('[data-act="mv-down"]').disabled = i === lines.length - 1 || isBuyIn(line) !== isBuyIn(lines[i + 1]) || blockOf(line) !== blockOf(lines[i + 1]);
    // #561: the sets of a rest line are named like other sets, but its first has no quantity.
    if (line.querySelector('[data-rest]')) {
      const sets = [...line.querySelector('.line-sets').children];
      sets.forEach((set, s) => {
        for (const element of set.querySelectorAll('[id], [for], [aria-describedby]')) {
          for (const attribute of ['id', 'for', 'aria-describedby']) renamed(element, attribute, /(-mv\d+)(-s\d+)?-/g, `$1${s === 0 ? '' : `-s${s + 1}`}-`);
        }
        for (const added of set.querySelectorAll('[data-f="line"]')) added.remove();
        set.querySelector('[data-rest]').name = s === 0 ? `${prefix}.Reps[${i}]` : `${prefix}.MoreSets[${more}].Reps`;
        if (s > 0) set.querySelector('.set-grid').append(hidden(`${prefix}.MoreSets[${more}].Line`, String(i), 'line'));
        const label = set.querySelector('[data-line-text]');
        label.textContent = sets.length === 1 ? format(label.dataset.lineText, m) : format(label.dataset.setText, m, s + 1);
        set.querySelector('[data-set-number]').textContent = String(s + 1);
        const remove = set.querySelector('[data-act="mv-rmset"]');
        remove.setAttribute('aria-label', format(remove.dataset.rmsetLabel, s + 1, name));
        remove.disabled = sets.length === 1;
        if (s > 0) more += 1;
      });
      line.querySelector('[data-act="mv-addset"]').disabled = sets.length >= Number(list.dataset.maxSets);
      return;
    }

    const shared = line.querySelector('.mv-unit');
    for (const field of shared?.querySelectorAll('[data-f]') ?? []) field.name = `${prefix}.Qty[${quantity}].${FIELDS[field.dataset.f]}`;
    const sets = [...line.querySelector('.line-sets').children];
    sets.forEach((set, s) => {
      const base = s === 0 ? `${prefix}.Qty[${quantity}]` : `${prefix}.MoreSets[${more}]`;
      for (const element of set.querySelectorAll('[id], [for], [aria-describedby]')) {
        for (const attribute of ['id', 'for', 'aria-describedby']) renamed(element, attribute, /(-mv\d+)(-s\d+)?-/g, `$1${s === 0 ? '' : `-s${s + 1}`}-`);
      }
      for (const added of set.querySelectorAll('[data-f="line"], [data-f="shared"]')) added.remove();
      for (const field of set.querySelectorAll('[data-f]')) {
        field.name = s === 0 && field.dataset.f === 'reps' ? `${prefix}.Reps[${i}]` : `${base}.${FIELDS[field.dataset.f]}`;
      }
      const grid = set.querySelector('.set-grid');
      grid.append(hidden(`${base}.Line`, String(i), 'line'));
      if (s > 0 && shared) grid.append(hidden(`${base}.SharedUnit`, 'true', 'shared'));
      const who = sets.length === 1 ? name : format(line.querySelector('.line-sets').dataset.setOf, name, s + 1);
      for (const element of set.querySelectorAll('[data-who-text]')) element.textContent = format(element.dataset.whoText, who);
      set.querySelector('[data-set-number]').textContent = String(s + 1);
      const remove = set.querySelector('[data-act="mv-rmset"]');
      remove.setAttribute('aria-label', format(remove.dataset.rmsetLabel, s + 1, name));
      remove.disabled = sets.length === 1;
      if (s > 0) more += 1;
    });
    line.querySelector('[data-act="mv-addset"]').disabled = sets.length >= Number(list.dataset.maxSets);
    quantity += 1;
  });
  list.hidden = lines.length === 0;
  const full = lines.length >= Number(list.dataset.max);
  const open = part.querySelector('[data-act="mv-open"]');
  if (open) open.disabled = full;
  for (const duplicate of list.querySelectorAll('[data-act="mv-dup"]')) duplicate.disabled = full;
  for (const line of lines) summarise(line);
};

// A copy of the line of a movement, from the sample of its kind, under its name.
const lineOf = (form, { kind, name, id, figure }) => {
  const sample = form.querySelector('[data-line-template]').content.querySelector(`li.mv-item[data-kind="${CSS.escape(kind)}"]`);
  const line = sample.cloneNode(true);
  for (const element of [line, ...line.querySelectorAll('*')]) {
    for (const attribute of [...element.attributes]) {
      if (attribute.value.includes('{name}')) attribute.value = attribute.value.replaceAll('{name}', name);
    }
    for (const node of element.childNodes) {
      if (node.nodeType === Node.TEXT_NODE && node.nodeValue.includes('{name}')) node.nodeValue = node.nodeValue.replaceAll('{name}', name);
    }
  }
  line.querySelector(':scope > [data-f="movement"]').value = id;
  line.dataset.figure = figure ?? 'neutral';
  // Marked so that numbering sets them again: two radios of one name lose one tick on the way.
  for (const checked of line.querySelectorAll('input[checked]')) checked.dataset.wasChecked = '';
  return line;
};

const addLine = (form, part, n, movement) => {
  const line = lineOf(form, movement);
  // A proposal offers to draw another movement, except in its warm-up.
  if (part.querySelector(`[name="Parts[${n - 1}].Warmup"]:is([type="hidden"], :checked)`)) {
    line.querySelector('.die')?.remove();
    line.classList.remove('has-die');
  }
  part.querySelector('[data-line-texts]').append(line);
};

const closePicker = (part) => {
  for (const picker of part.querySelectorAll('[data-live-filter]')) picker.remove();
  const open = part.querySelector('[data-act="mv-open"]');
  if (open) open.hidden = false;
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
    numberLines(part, i, n);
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
    // The % of 1RM prescribed belongs to the set it was given to.
    row.querySelector('[data-set-percent]')?.remove();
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
  // The picker of a part, copied from the template; its button comes back when it closes.
  'mv-open': (form, part, n, count, button) => {
    const picker = form.querySelector('[data-line-template]').content.querySelector('[data-live-filter]').cloneNode(true);
    for (const element of [picker, ...picker.querySelectorAll('*')]) {
      renamed(element, 'name', /^Parts\[\d+\]/, `Parts[${n - 1}]`);
      for (const attribute of RENUMBERED) renamed(element, attribute, /\bp\d+(?=-)/g, `p${n}`);
      if (element.name === 'Action') renamed(element, 'value', /^(mv-[a-z]+-)\d+/, `$1${n}`);
    }
    const listed = new Set([...part.querySelectorAll('[data-f="movement"]')].map((field) => field.value));
    for (const box of picker.querySelectorAll('input[data-kind]')) {
      if (!listed.has(box.value)) continue;
      const note = document.createElement('span');
      note.className = 'muted small';
      note.textContent = ` ${picker.dataset.listed}`;
      box.parentElement.append(note);
    }
    // The sample is full of lines, which says nothing of this part; the picker disables the button until a tick.
    const add = picker.querySelector('[data-add]');
    add.disabled = false;
    button.hidden = true;
    button.after(picker);
    return { wire: () => filterAsYouType(part), focus: () => `p${n}-pick-h` };
  },
  // A movement the catalogue lacks: listed under its name, and added when the session is saved (#199).
  'mv-new': (form, part, n, count, button) => {
    const picker = button.closest('[data-live-filter]');
    const field = picker.querySelector('input[name$=".NewName"]');
    const name = field.value.trim();
    if (name.length < 2 || name.length > field.maxLength) {
      const block = button.previousElementSibling;
      const error = block.querySelector('.error-msg') ?? block.appendChild(Object.assign(document.createElement('p'), { className: 'error-msg' }));
      error.textContent = button.dataset.invalid;
      field.setAttribute('aria-invalid', 'true');
      return { focus: () => field.id };
    }
    const list = part.querySelector('[data-line-texts]');
    const known = [...picker.querySelectorAll('input[data-kind]')].find((box) => box.dataset.name.toLowerCase() === name.toLowerCase());
    if (list.children.length < Number(list.dataset.max)) {
      addLine(form, part, n, known ? { kind: known.dataset.kind, name: known.dataset.name, id: known.value, figure: known.dataset.figure }
        : { kind: button.dataset.kind, name, id: `new:${name}` });
    }
    closePicker(part);
    return { focus: () => `p${n}-mv` };
  },
  'mv-close': (form, part, n) => {
    closePicker(part);
    const open = part.querySelector('[data-act="mv-open"]');
    return { focus: () => (open && !open.disabled ? open.id : `p${n}-mv`) };
  },
  // The same movement can be on several lines (#91): a ticked movement is added even when listed. The ticked
  // movements come in the order they were ticked (#465); one the server rendered ticked has no number and comes first.
  'mv-add': (form, part, n) => {
    const list = part.querySelector('[data-line-texts]');
    const ticked = [...part.querySelectorAll('[data-live-filter] input[data-kind]:checked')]
      .sort((a, b) => Number(a.dataset.tick ?? 0) - Number(b.dataset.tick ?? 0));
    for (const box of ticked) {
      if (list.children.length >= Number(list.dataset.max)) break;
      addLine(form, part, n, { kind: box.dataset.kind, name: box.dataset.name, id: box.value, figure: box.dataset.figure });
    }
    closePicker(part);
    const open = part.querySelector('[data-act="mv-open"]');
    return { focus: () => (open && !open.disabled ? open.id : `p${n}-mv`) };
  },
  // Moving or removing a line ends a replacement.
  'mv-up': (form, part, n, count, button) => {
    closePicker(part);
    const line = button.closest('.mv-item');
    line.previousElementSibling.before(line);
    return { focus: () => `p${n}-mv` };
  },
  'mv-down': (form, part, n, count, button) => {
    closePicker(part);
    const line = button.closest('.mv-item');
    line.nextElementSibling.after(line);
    return { focus: () => `p${n}-mv` };
  },
  // A copy of the line just below it, with what is typed in it (#470); the two lines are not linked afterwards.
  'mv-dup': (form, part, n, count, button) => {
    closePicker(part);
    const line = button.closest('.mv-item');
    line.querySelector('.line-menu').open = false;
    const copy = line.cloneNode(true);
    const fields = line.querySelectorAll('input, select, textarea');
    copy.querySelectorAll('input, select, textarea').forEach((field, i) => {
      if (field.type !== 'checkbox' && field.type !== 'radio') field.value = fields[i].value;
    });
    copy.querySelector('.mv-fold').open = false;
    copy.querySelector(':scope > [data-open]').value = 'false';
    line.after(copy);
    const notice = part.querySelector('[data-line-notice]');
    return {
      focus: () => {
        const at = [...copy.parentElement.children].indexOf(copy) + 1;
        notice.querySelector('.alert-body').textContent = format(notice.dataset.lineNotice, line.dataset.name, at);
        notice.hidden = false;
        return copy.querySelector('.mv-head').id;
      },
    };
  },
  'mv-remove': (form, part, n, count, button) => {
    closePicker(part);
    button.closest('.mv-item').remove();
    return { focus: () => `p${n}-mv` };
  },
  // A set added to a line copies its last one (#138), but not its warm-up mark.
  'mv-addset': (form, part, n, count, button) => {
    const line = button.closest('.mv-item');
    const last = line.querySelector('.line-sets').lastElementChild;
    const set = last.cloneNode(true);
    const selects = last.querySelectorAll('select');
    set.querySelectorAll('select').forEach((select, i) => { select.value = selects[i].value; });
    for (const box of set.querySelectorAll('input[data-f="warmup"][type="checkbox"]')) {
      box.checked = false;
      delete box.dataset.wasChecked;
    }
    line.querySelector('.line-sets').append(set);
    line.querySelector('.mv-fold').open = true;
    return { focus: () => button.id };
  },
  'mv-rmset': (form, part, n, count, button) => {
    const addSet = button.closest('.mv-item').querySelector('[data-act="mv-addset"]');
    button.closest('li').remove();
    return { focus: () => addSet.id };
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
  // What a duplication said is about the form before this act.
  for (const notice of form.querySelectorAll('[data-line-notice]')) notice.hidden = true;
  // Renumbering renames radios, and two of one name would lose one of their ticks: they are set again at the end.
  for (const ticked of form.querySelectorAll('input:checked')) ticked.dataset.wasChecked = '';
  const { added, wire, focus } = act(form, part, parts.indexOf(part) + 1, parts.length, button);
  numberParts(form);
  for (const ticked of form.querySelectorAll('input[data-was-checked]')) {
    ticked.checked = true;
    delete ticked.dataset.wasChecked;
  }
  if (added) enhance(added);
  wire?.();
  // What was copied may hold buttons that need the server (offline.js).
  document.dispatchEvent(new Event('chalker:changed'));
  goTo(focus());
});

// The count typed decides what − and + can do.
document.addEventListener('input', (event) => {
  if (event.target.matches?.('[data-times]')) numberParts(event.target.closest('form'));
});

// What is typed in a new session is kept on the phone until it is saved or queued (#199), so that closing the app
// loses nothing. The parts are kept as they are on screen, values written into their markup.
const DRAFTS = 'chalker-draft:';
const draftKey = () => `${DRAFTS}${document.body.dataset.athlete}`;

const forgetDrafts = () => {
  for (const key of Object.keys(localStorage)) {
    if (key.startsWith(DRAFTS)) localStorage.removeItem(key);
  }
};

// The date is kept once it was chosen: not the "now" a form opens on, but also a date the server drew back (#704).
const snapshotOf = (form) => {
  const date = form.querySelector('input[name="Date"]');
  const drawnBack = date.dataset.now && !document.body.dataset.kept
    && date.defaultValue.slice(0, 16) !== localMinute(date.dataset.zone, Date.parse(date.dataset.now));
  return {
    date: date.value === date.defaultValue && !drawnBack ? null : date.value,
    notes: form.querySelector('textarea[name="Notes"]').value,
    rpe: form.querySelector('input[name="Rpe"]:checked')?.value ?? null,
    parts: [...form.querySelectorAll('section.part')].map((part) => {
      const copy = part.cloneNode(true);
      const fields = [...part.querySelectorAll('input, textarea, select')];
      [...copy.querySelectorAll('input, textarea, select')].forEach((field, i) => {
        const now = fields[i];
        if (now.type === 'radio' || now.type === 'checkbox') field.toggleAttribute('checked', now.checked);
        else if (now.tagName === 'SELECT') [...field.options].forEach((option, o) => option.toggleAttribute('selected', now.options[o].selected));
        else if (now.tagName === 'TEXTAREA') field.textContent = now.value;
        else field.setAttribute('value', now.value);
      });
      return copy.outerHTML;
    }),
  };
};

const restore = (form, snapshot) => {
  const holder = document.createElement('template');
  holder.innerHTML = snapshot.parts.join('');
  const parts = [...holder.content.children];
  for (const old of form.querySelectorAll('section.part')) old.remove();
  form.querySelector('.add-part').before(...parts);
  if (snapshot.date) form.querySelector('input[name="Date"]').value = snapshot.date;
  form.querySelector('textarea[name="Notes"]').value = snapshot.notes;
  const rated = form.querySelector(`input[name="Rpe"][value="${snapshot.rpe}"]`);
  if (rated) rated.checked = true;
  numberParts(form);
  for (const part of parts) {
    window.htmx?.process(part);
    enhance(part);
  }
  document.dispatchEvent(new Event('chalker:changed'));
};

// The server's answer to a plan it refused lacks the score and the RPE that were hidden, as they were not sent (ADR 0052):
// they are taken back from the draft, whose parts are those of the form.
const restoreResults = (form, kept) => {
  const holder = document.createElement('template');
  holder.innerHTML = kept.parts.join('');
  if (kept.parts.length !== form.querySelectorAll('section.part').length) return;
  for (const given of holder.content.querySelectorAll('[data-when="past"] input[name]')) {
    const same = [...form.querySelectorAll(`input[name="${CSS.escape(given.name)}"]`)];
    if (given.type !== 'radio') same.forEach((field) => { field.value = given.getAttribute('value') ?? ''; });
    else if (given.hasAttribute('checked')) same.forEach((field) => { field.checked = field.value === given.value; });
  }
  const rated = kept.rpe && form.querySelector(`input[name="Rpe"][value="${kept.rpe}"]`);
  if (rated) rated.checked = true;
  document.dispatchEvent(new Event('chalker:changed'));
};

// Takes up the draft of a new session, then keeps it as it changes. `done` forgets it, once saved or queued.
const keepDraft = (form, noticeOf, drawn) => {
  let timer = null;
  let over = false;
  const write = () => {
    if (timer === null || over) return;
    clearTimeout(timer);
    timer = null;
    localStorage.setItem(draftKey(), JSON.stringify(snapshotOf(form)));
  };
  const changed = () => {
    clearTimeout(timer);
    timer = setTimeout(write, 300);
  };

  let kept = null;
  try {
    kept = JSON.parse(localStorage.getItem(draftKey()));
  } catch {
    // Unreadable: as if there were none.
  }
  // A page that says what is wrong, or a form just drawn by the server, is left as it is.
  if (kept?.parts?.length && !drawn && !form.querySelector('.error-summary')) {
    restore(form, kept);
    const notice = noticeOf();
    notice.querySelector('[data-draft-discard]').addEventListener('click', () => {
      over = true;
      localStorage.removeItem(draftKey());
      location.reload();
    });
    form.prepend(notice);
  } else if (kept?.parts?.length && !drawn && isAhead(form)) {
    restoreResults(form, kept);
  }

  for (const type of ['input', 'change']) form.addEventListener(type, changed);
  form.addEventListener('click', (event) => {
    if (event.target.closest('button[data-act]')) changed();
  });
  if (drawn) changed();
  window.addEventListener('pagehide', write);
  document.addEventListener('visibilitychange', write);

  return {
    done: () => {
      over = true;
      localStorage.removeItem(draftKey());
    },
  };
};
