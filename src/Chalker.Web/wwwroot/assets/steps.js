// « WOD libre » one step at a time (#741, ADR 0053). The page holds every step; this script shows one, keeps what is
// entered in one object (the draft, the outbox and a refused post give it back as it was) and writes the fields of the
// session form when the summary is sent. Each step is an entry of the history: the back button goes back one step.
// It uses format() and isAhead() from session-form.js, searchKey() from movement-picker.js, wireTileArrows() from
// skills.js and copyOf() from outbox.js, which calls `flow` once every script has run.
const flow = (() => {
  const form = document.getElementById('steps-form');
  if (!form) return null;
  const text = form.dataset;
  const $ = (selector, root = form) => root.querySelector(selector);
  const $$ = (selector, root = form) => [...root.querySelectorAll(selector)];
  const section = (step) => $(`section[data-step="${step}"]`);
  const copy = (name) => document.querySelector(`template[data-copy="${name}"]`).content.firstElementChild.cloneNode(true);
  const whole = (value, min, max) => {
    const typed = String(value ?? '').trim();
    return /^\d+$/.test(typed) && Number(typed) >= min && Number(typed) <= max ? Number(typed) : null;
  };
  const clock = (seconds) => `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;

  // --- What is entered -------------------------------------------------------------------------------------------

  const newPart = (type) => ({ type, duration: '12', times: '1', withBuyIn: false, buyIn: [], lines: [], score: { unit: 'rounds', rounds: '0', last: 'detail', extra: '', total: '' } });
  const empty = () => ({ parts: [], date: null, rpe: null, notes: '', at: { step: 'type', part: 0 } });
  let state = empty();

  const ahead = () => isAhead(form);
  const countOf = (line) => (line.max ? 0 : Number(line.count === 's' ? line.seconds : line.n));
  // #750: the lines of the buy-in, kept aside while its box is not ticked. They are in none of the figures of a round.
  const buyInOf = (part) => (part.withBuyIn ? part.buyIn : []);
  const lineCount = (part) => buyInOf(part).length + part.lines.length;
  // A single movement in max reps: the score is then a number of reps.
  const isMax = (part) => part.lines.length === 1 && part.lines[0].max === true;
  // #742: which types of part have a score to give. The others join with their steps (#744 to #747).
  const scored = (part) => ['amrap', 'emom', 'fortime'].includes(part.type);
  // A part the athlete chose the type of, then left before giving it a movement.
  const started = (part) => part.lines.length > 0 || part.buyIn.length > 0;
  const isEmom = (part) => part?.type === 'emom';
  // An EMOM has one number (#743).
  const unitOf = (part) => (isMax(part) || isEmom(part) ? 'reps' : part.score.unit);
  const roundOf = (part) => part.lines.reduce((sum, line) => sum + countOf(line), 0);
  const typeName = (type) => $(`[data-type="${type}"] .pick-name`).textContent;
  const titleOf = (part) => `${Number(part.times) > 1 ? `${Number(part.times)}× ` : ''}${typeName(part.type)} ${part.duration}′`;
  // The movements of an EMOM follow one another (#743): how long one turn lasts, and the movements of the first minute that
  // is not filled, as the server checks them (SessionInput.FillMinutes).
  const turnOf = (part) => part.lines.reduce((sum, line) => sum + Number(line.seconds), 0);
  const unfilled = (part) => {
    let into = 0;
    let sharing = [];
    for (const line of part.lines) {
      const seconds = Number(line.seconds);
      // A whole minute takes none of the one left open before it.
      if (into > 0 && seconds % 60 === 0) return sharing;
      sharing = into > 0 ? [...sharing, line] : [line];
      if (into > 0 && into + seconds > 60) return sharing;
      into = (into + seconds) % 60;
    }
    return into === 0 ? [] : sharing;
  };
  const reps = (count) => format(count === 1 ? text.textRepsOne : text.textRepsOther, count);

  const loadUnit = (load) => $(`[data-of="${load}"]`).dataset.loadUnit;
  // "15 reps · 9 kg" in a list, "15 · 9 kg" on a tile of the summary; "0:30 · 60 cm" in an EMOM, counted in seconds.
  const said = (line, short = false) => [
    line.max ? text.textMax : line.count === 's' ? clock(Number(line.seconds)) : line.count === 'reps' ? (short ? line.n : reps(Number(line.n))) : `${line.n} ${line.count}`,
    line.load && line.value ? `${line.value} ${loadUnit(line.load)}${line.pair ? ' ×2' : ''}` : '',
  ].filter(Boolean).join(' · ');

  const extraOf = (part) => (part.score.last === 'total' ? whole(part.score.extra || '0', 0, 99999) ?? 0
    : part.lines.reduce((sum, line) => sum + (whole(line.done, 0, countOf(line)) ?? 0), 0));
  const scoreOf = (part) => {
    const inReps = unitOf(part) === 'reps';
    const extra = inReps ? whole(part.score.total, 0, 99999) ?? 0 : extraOf(part);
    const rounds = inReps ? 0 : whole(part.score.rounds, 0, 999) ?? 0;
    if (rounds === 0) return reps(extra);
    return extra === 0 ? format(text.textRounds, rounds) : format(text.textExtra, rounds, extra);
  };

  // The fields of the session form (SessionForm.cs), one quantity per line.
  const fieldsOf = () => {
    const fields = [];
    const marked = !ahead();
    state.parts.forEach((part, p) => {
      const add = (name, value) => fields.push([`Parts[${p}].${name}`, String(value ?? '')]);
      const emom = isEmom(part);
      add('Type', part.type);
      add(emom ? 'IntervalCount' : 'DurationMin', part.duration);
      if (emom) add('IntervalSeconds', 60);
      add('Times', part.times);
      const buyIn = buyInOf(part);
      [...buyIn, ...part.lines].forEach((line, i) => {
        if (i < buyIn.length) add('BuyIn', i);
        add(`Movements[${i}]`, line.id);
        add(`Reps[${i}]`, line.count === 'reps' && !line.max ? line.n : '');
        if (emom) {
          add(`Intervals[${i}].Line`, i);
          add(`Intervals[${i}].Value`, clock(Number(line.seconds)));
        }
        const counted = line.count !== 'reps' && !emom;
        add(`Qty[${i}].Line`, i);
        add(`Qty[${i}].Unit`, counted ? line.count : line.value ? loadUnit(line.load) : '');
        add(`Qty[${i}].Value`, counted ? countOf(line) : line.value);
        if (!counted && line.value && line.pair) add(`Qty[${i}].Pair`, 'true');
      });
      if (!marked || !scored(part)) return;
      const { rounds, last, extra, total } = part.score;
      if (emom) {
        add('TotalReps', total);
        return;
      }
      const unit = unitOf(part);
      add('Rounds', unit === 'reps' ? '0' : rounds);
      if (unit === 'reps' || last === 'total') {
        add('LastRoundState', 'total');
        add('ExtraReps', (unit === 'reps' ? total : extra) || '0');
      } else {
        add('LastRoundState', 'partial');
        [...buyIn.map(() => ''), ...part.lines.map((line) => line.done)].forEach((done, i) => add(`LastRound[${i}]`, done));
      }
    });
    return fields;
  };

  form.addEventListener('formdata', (event) => {
    for (const [name, value] of fieldsOf()) event.formData.append(name, value);
    if (ahead()) event.formData.delete('Rpe');
    // The radios that only choose what a step shows.
    for (const name of [...event.formData.keys()]) if (name.startsWith('st-')) event.formData.delete(name);
    event.formData.append('Steps', JSON.stringify({ ...state, date: $('#date').value }));
  });

  // --- The draft -------------------------------------------------------------------------------------------------

  // Its own key: it never opens in the long form, nor that form's here. forgetDrafts() takes both away.
  const KEY = `${DRAFTS}steps:${document.body.dataset.athlete}`;
  let timer = null;
  // False while the page shows something else than the draft: a change of the outbox being corrected.
  let drafting = true;
  const write = () => {
    if (timer === null) return;
    clearTimeout(timer);
    timer = null;
    if (!drafting) return;
    // A session with no part left keeps no draft.
    if (state.parts.length > 0) localStorage.setItem(KEY, JSON.stringify(state));
    else localStorage.removeItem(KEY);
  };
  const changed = () => {
    clearTimeout(timer);
    timer = setTimeout(write, 300);
  };
  window.addEventListener('pagehide', write);
  document.addEventListener('visibilitychange', write);

  // --- Errors, each on its step -----------------------------------------------------------------------------------

  const fail = (id, message) => {
    const error = document.getElementById(`${id}-err`);
    error.querySelector('span').textContent = message;
    error.hidden = false;
    const field = document.getElementById(id);
    field?.setAttribute('aria-invalid', 'true');
    if (field && field.type !== 'hidden') field.focus();
    error.scrollIntoView({ block: 'nearest' });
    return false;
  };
  const clear = (root) => {
    for (const error of $$('[id$="-err"]', root)) error.hidden = true;
    for (const field of $$('[aria-invalid]', root)) field.removeAttribute('aria-invalid');
  };

  // --- Durations: tiles of the usual ones and a wheel, always on the same value ------------------------------------

  const put = (id, value) => {
    const field = document.getElementById(id);
    field.value = String(value);
    field.dispatchEvent(new Event('change', { bubbles: true }));
  };
  for (const tile of $$('input[data-fill]')) tile.addEventListener('change', () => put(tile.dataset.fill, tile.value));
  for (const column of $$('[data-wheel]')) {
    const { wheel, part, by, text: words } = column.dataset;
    const field = document.getElementById(wheel);
    const from = Number(column.getAttribute('aria-valuemin'));
    const last = (Number(column.getAttribute('aria-valuemax')) - from) / Number(by);
    const list = document.createElement('ul');
    list.setAttribute('role', 'presentation');
    for (let i = 0; i <= last; i += 1) {
      const item = document.createElement('li');
      item.setAttribute('aria-hidden', 'true');
      item.textContent = String(from + i * Number(by)).padStart(part === 'sec' ? 2 : 1, '0');
      list.append(item);
    }
    column.append(list);
    const height = () => list.firstChild.offsetHeight;
    const bound = (i) => Math.max(0, Math.min(last, i));
    const shown = () => {
      const value = Number(field.value);
      return part === 'min' ? Math.floor(value / 60) : part === 'sec' ? value % 60 : value;
    };
    const index = () => bound(Math.round((shown() - from) / Number(by)));
    const paint = (at) => [...list.children].forEach((item, i) => item.classList.toggle('is-on', i === at));
    const show = () => {
      const at = index();
      const value = from + at * Number(by);
      paint(at);
      column.setAttribute('aria-valuenow', String(value));
      column.setAttribute('aria-valuetext', format(words, value));
      if (height() > 0) column.scrollTop = at * height();
    };
    const set = (at) => {
      const value = from + bound(at) * Number(by);
      const now = Number(field.value);
      const total = part === 'min' ? value * 60 + (now % 60) : part === 'sec' ? now - (now % 60) + value : value;
      // The bounds of a movement's duration follow the type of its part.
      const { least, most } = column.closest('.wheel').dataset;
      put(wheel, least ? Math.max(Number(least), Math.min(Number(most), total)) : total);
    };
    let settled;
    column.addEventListener('scroll', () => {
      if (height() === 0) return;
      const at = bound(Math.round(column.scrollTop / height()));
      paint(at);
      clearTimeout(settled);
      settled = setTimeout(() => { if (height() > 0 && at !== index()) set(at); }, 120);
    }, { passive: true });
    list.addEventListener('click', (event) => {
      const at = [...list.children].indexOf(event.target);
      if (at >= 0) set(at);
    });
    column.addEventListener('keydown', (event) => {
      const move = { ArrowUp: 1, ArrowDown: -1, PageUp: 5, PageDown: -5 }[event.key];
      if (move) set(index() + move);
      else if (event.key === 'Home' || event.key === 'End') set(event.key === 'Home' ? 0 : last);
      else return;
      event.preventDefault();
    });
    field.addEventListener('change', () => {
      show();
      for (const tile of $$(`input[data-fill="${wheel}"]`)) tile.checked = tile.value === field.value;
    });
    // Nothing is measured while the step is hidden.
    new ResizeObserver(show).observe(column);
  }

  // − and + around a count.
  form.addEventListener('click', (event) => {
    const button = event.target.closest('[data-less], [data-more]');
    if (!button) return;
    const stepper = button.closest('[data-stepper]');
    const input = $('input', stepper);
    const by = Number(stepper.dataset.by) * ('less' in button.dataset ? -1 : 1);
    const now = whole(input.value, 0, 99999) ?? 0;
    input.value = String(Math.max(Number(stepper.dataset.min), Math.min(Number(stepper.dataset.max), now + by)));
    input.dispatchEvent(new Event('input', { bubbles: true }));
  });

  // --- The steps --------------------------------------------------------------------------------------------------

  let at = state.at;
  const part = () => state.parts[at.part];
  // The steps of the movements are those of a round, or of the buy-in: `list` says which.
  const linesOf = (to) => state.parts[to.part][to.list ?? 'lines'];
  const stepOf = (to) => (to.list === 'buyIn' ? 'buyIn' : 'round');
  const draw = (root, line) => {
    // A figure this page does not hold is the neutral one.
    $('use', root).setAttribute('href', document.getElementById(`fig-${line.figure}`) ? `#fig-${line.figure}` : '#fig-neutral');
  };
  const fill = (kind, line, name, note, words) => {
    const item = copy(kind);
    draw(item, line);
    $(name, item).textContent = line.name;
    if (note) $(note, item).textContent = words;
    return item;
  };

  // The choice of movements: tiles, a search, and at the top what is already in the round.
  const search = $('#st-q');
  const filter = () => {
    const asked = search.value.trim();
    const words = asked.split(/\s+/).map(searchKey).filter(Boolean);
    let found = 0;
    for (const group of $$('[data-group]')) {
      let any = false;
      for (const tile of $$('a.pick', group)) {
        const fits = words.every((word) => tile.dataset.key.includes(word));
        tile.parentElement.hidden = !fits;
        any ||= fits;
        found += fits ? 1 : 0;
      }
      group.hidden = !any;
    }
    const status = $('[data-found]');
    status.hidden = asked === '';
    status.textContent = found === 0 ? format(status.dataset.none, asked) : found === 1 ? status.dataset.one : format(status.dataset.other, found);
    $('[data-groups]').hidden = asked !== '';
    $('[data-missing]').hidden = !(asked !== '' && found === 0);
    const create = $('[data-create] span');
    create.textContent = format(create.dataset.text, asked);
    $('[data-chosen]').hidden = asked !== '' || linesOf(at).length === 0;
  };
  search.addEventListener('input', () => {
    clear(section('moves'));
    filter();
  });

  // The figures of one movement: only the fields it takes. `figure` is the line as it will be, kept on « Ajouter ».
  let figure = null;
  const followCount = () => {
    for (const tile of $$('input[data-fill="st-n"]')) tile.checked = tile.value === $('#st-n').value.trim();
  };
  for (const type of ['input', 'change']) $('#st-n').addEventListener(type, followCount);
  const alone = () => part().type === 'amrap' && at.list !== 'buyIn' && part().lines.every((_, i) => i === at.line);
  const showFigures = () => {
    const unit = { cal: 'cal', m: 'm' }[figure.count];
    const on = (name, shown) => { $(`[data-of="${name}"]`).hidden = !shown; };
    on('unit', figure.machine);
    // Max reps is for a movement alone in the rounds (#750).
    on('goal', figure.count === 'reps' && alone());
    on('max', figure.max);
    $('[data-of="max"]').textContent = $('[data-of="max"]').dataset[buyInOf(part()).length > 0 ? 'after' : 'alone'];
    on('seconds', figure.count === 's');
    on('n', figure.count !== 's' && !figure.max);
    on('quick', (figure.count === 'reps' && !figure.max) || figure.count === 'cal');
    on('quick-m', figure.count === 'm');
    followCount();
    const { dataset } = $('[data-of="seconds"] .wheel');
    const [least, most] = isEmom(part()) ? [dataset.emomLeast, dataset.emomMost] : [dataset.setLeast, dataset.setMost];
    Object.assign(dataset, { least, most });
    $('[data-wheel="st-seconds"][data-part="min"]').setAttribute('aria-valuemax', String(Number(most) / 60));
    for (const load of ['dumbbell', 'kettlebell', 'ball', 'box', 'barbell']) on(load, figure.load === load);
    const box = $('[data-of="n"]');
    const stepper = $('[data-stepper]', box);
    $('label', box).textContent = box.dataset[unit ?? 'reps'];
    $('[data-unit-of]', box).textContent = unit ?? box.dataset.repsUnit;
    [stepper.dataset.max, stepper.dataset.by] = unit ? ['9999', unit === 'm' ? '100' : '1'] : ['999', '1'];
  };
  const openFigures = () => {
    const root = section('figures');
    if (at.line !== undefined) {
      figure = { ...linesOf(at)[at.line] };
    } else {
      const tile = at.id ? $(`[data-group] a[data-id="${CSS.escape(at.id)}"]`) : null;
      const { count = 'reps', load = '', figure: symbol = 'neutral', name = at.name } = tile?.dataset ?? {};
      const start = load ? $(`[data-of="${load}"]`).dataset.start ?? '' : '';
      // In an EMOM a movement is given its duration alone; what it is counted in says the unit of the score (#743).
      const emom = isEmom(part());
      figure = { id: at.id ?? `new:${at.name}`, name, figure: symbol, count: emom ? 's' : count, countedIn: count, machine: count === 'cal' && !emom, n: count === 'm' ? '400' : '10', seconds: '60', load, value: start, pair: false, done: '', max: false };
    }
    // With another movement, a movement in max reps is given its reps.
    figure.max = figure.max === true && alone();
    for (const radio of $$('input[name="st-goal"]', root)) radio.checked = (radio.value === 'max') === figure.max;
    $('[data-movement]', root).textContent = figure.name;
    $('[data-movement-figure]', root).replaceChildren($('svg', fill('pick', figure, '.pick-name')));
    $('#st-n').value = figure.n;
    put('st-seconds', figure.seconds);
    for (const radio of $$('input[name="st-unit"]', root)) radio.checked = radio.value === figure.count;
    if (figure.load === 'barbell') $('#st-barbell').value = figure.value;
    else if (figure.load) {
      const box = $(`[data-of="${figure.load}"]`);
      for (const radio of $$('input[type="radio"]', box)) radio.checked = radio.value === figure.value;
      const pair = $('[data-pair]', box);
      if (pair) pair.checked = figure.pair;
    }
    const next = $('[data-next]', root);
    next.textContent = at.line === undefined ? next.dataset.add : next.dataset.save;
    showFigures();
  };
  for (const radio of $$('input[name="st-unit"]')) {
    radio.addEventListener('change', () => {
      figure.count = radio.value;
      $('#st-n').value = radio.value === 'm' ? '400' : '10';
      clear(section('figures'));
      showFigures();
    });
  }
  for (const radio of $$('input[name="st-goal"]')) {
    radio.addEventListener('change', () => {
      figure.max = radio.value === 'max';
      clear(section('figures'));
      showFigures();
    });
  }
  const keepFigures = () => {
    if (figure.max) {
      // No number to give.
    } else if (figure.count === 's') {
      figure.seconds = $('#st-seconds').value;
    } else {
      const n = whole($('#st-n').value, 1, figure.count === 'reps' ? 999 : 9999);
      if (n === null) return fail('st-n', figure.count === 'reps' ? text.textBadReps : text.textBadVolume);
      figure.n = String(n);
    }
    if (figure.load === 'barbell') {
      const typed = $('#st-barbell').value.trim().replace('.', ',');
      const kg = Number(typed.replace(',', '.'));
      if (typed !== '' && !(/^\d{1,3}(,\d{1,2})?$/.test(typed) && kg > 0 && kg <= 500)) return fail('st-barbell', text.textBadLoad);
      figure.value = typed;
    } else if (figure.load) {
      const box = $(`[data-of="${figure.load}"]`);
      figure.value = $('input[type="radio"]:checked', box).value;
      figure.pair = $('[data-pair]', box)?.checked ?? false;
    }
    if (at.line === undefined) linesOf(at).push(figure);
    else linesOf(at)[at.line] = figure;
    return true;
  };

  const drawLines = () => {
    const root = section(at.step);
    const lines = linesOf(at);
    $('[data-lines]', root).replaceChildren(...lines.map((line, i) => {
      const item = fill('line', line, '.row-title', '.mv-sum', said(line));
      const menu = $('summary', item);
      menu.setAttribute('aria-label', format(menu.dataset.label, line.name));
      $('[data-edit]', item).addEventListener('click', (event) => {
        event.preventDefault();
        go({ step: 'figures', part: at.part, list: at.list, line: i });
      });
      for (const button of $$('[data-move]', item)) {
        const to = i + Number(button.dataset.move);
        button.disabled = to < 0 || to >= lines.length;
        button.addEventListener('click', () => {
          lines.splice(to, 0, ...lines.splice(i, 1));
          relist(to);
        });
      }
      $('[data-remove]', item).addEventListener('click', () => {
        lines.splice(i, 1);
        relist(Math.min(i, lines.length - 1));
      });
      return item;
    }));
    $('[data-lines]', root).hidden = lines.length === 0;
    $('[data-add-move]', root).disabled = lineCount(part()) >= Number(text.maxLines);
    $('[data-max-hint]').hidden = !isMax(part());
    if (at.step !== 'round') return;
    // How many turns of the movements an EMOM holds: « 4 fois », or « 3 fois, puis 1:00 ».
    const turns = $('[data-turn]', root);
    turns.hidden = !isEmom(part()) || problemOf(part()) !== null;
    if (turns.hidden) return;
    const [total, turn] = [Number(part().duration) * 60, turnOf(part())];
    const left = total % turn;
    $('span', turns).textContent = format(turns.dataset.turn, clock(turn));
    $('output', turns).value = left === 0 ? format(turns.dataset.whole, total / turn) : format(turns.dataset.rest, Math.floor(total / turn), clock(left));
  };
  // What is wrong with the movements of a part, as the id of the place that says it and the message; null when nothing is.
  const problemOf = (given) => {
    if (given.lines.length === 0) return ['st-round', text.textEmpty];
    if (isEmom(given)) {
      const sharing = unfilled(given);
      if (sharing.length > 0) {
        const words = { 1: text.textMinuteOne, 2: text.textMinuteTwo }[sharing.length] ?? text.textMinuteOther;
        return ['st-minute', format(words, new Intl.ListFormat('fr').format(sharing.map((line) => line.name)), turnOf({ lines: sharing }))];
      }
      const [turn, total] = [turnOf(given), Number(given.duration) * 60];
      return turn > total ? ['st-minute', format(text.textTooLong, clock(turn), clock(total))] : null;
    }
    const max = given.lines.find((line) => line.max);
    return max && !isMax(given) ? ['st-round', format(text.textMaxAlone, max.name)] : null;
  };
  const relist = (focus) => {
    clear(section(at.step));
    drawLines();
    changed();
    ($$('[data-lines] summary', section(at.step))[focus] ?? $('[data-add-move]', section(at.step))).focus();
  };

  // The score of each part done, under the date.
  const drawScore = (given, p) => {
    const box = copy(given.type);
    for (const element of [box, ...box.querySelectorAll('*')]) {
      for (const attribute of [...element.attributes]) {
        if (attribute.value.includes('{p}')) attribute.value = attribute.value.replaceAll('{p}', `p${p + 1}`);
      }
    }
    // With several parts, each score is a card that names its part.
    if (state.parts.length > 1) {
      box.classList.add('card');
      $('h2', box).textContent = titleOf(given);
    }
    const { score } = given;
    const field = (name) => $(`#st-p${p + 1}-${name}`, box);
    if (isEmom(given)) {
      field('total').value = score.total;
      field('total').addEventListener('input', () => { score.total = field('total').value.trim(); });
      const unit = $('[data-cal]', box);
      if (given.lines.every((line) => line.countedIn === 'cal')) unit.textContent = unit.dataset.cal;
      return box;
    }
    const round = roundOf(given);
    field('rounds').value = score.rounds;
    field('extra').value = score.extra;
    field('total').value = score.total;
    field(`in-${unitOf(given)}`).checked = true;
    $('[data-units]', box).hidden = isMax(given);
    field('total-hint').hidden = buyInOf(given).length === 0;
    field(`last-${score.last}`).checked = true;
    const hint = field('extra-hint');
    hint.textContent = format(hint.dataset.text, round);
    field('extra').closest('[data-stepper]').dataset.max = String(round - 1);
    $('[data-last="detail"] .tiles', box).replaceChildren(...given.lines.map((line, i) => {
      const tile = fill('entry', line, '.tile-name');
      const input = $('input', tile);
      const unit = $('.unit', tile);
      input.id = `st-p${p + 1}-lr${i + 1}`;
      unit.id = `${input.id}-of`;
      $('label', tile).htmlFor = input.id;
      input.setAttribute('aria-describedby', `${unit.id} st-p${p + 1}-tiles-err`);
      input.value = line.done ?? '';
      unit.textContent = format(unit.dataset.text, `${countOf(line)}${line.count === 'reps' ? '' : ` ${line.count}`}`);
      input.addEventListener('input', () => { line.done = input.value.trim(); });
      return tile;
    }));
    const follow = () => {
      // The choice made for a round comes back with one.
      if (!isMax(given)) score.unit = field('in-reps').checked ? 'reps' : 'rounds';
      score.last = field('last-total').checked ? 'total' : 'detail';
      for (const name of ['rounds', 'extra', 'total']) score[name] = field(name).value.trim();
      for (const element of $$('[data-in]', box)) element.hidden = element.dataset.in !== unitOf(given);
      for (const element of $$('[data-last]', box)) element.hidden = element.dataset.last !== score.last;
      $('[data-score]', box).value = scoreOf(given);
    };
    box.addEventListener('input', follow);
    box.addEventListener('change', follow);
    follow();
    return box;
  };
  const checkScore = (given, p) => {
    const id = (name) => `st-p${p + 1}-${name}`;
    const { rounds, last, extra, total } = given.score;
    if (isEmom(given)) return whole(total, 1, 99999) !== null || fail(id('total'), total === '' ? text.textNoResult : text.textBadResult);
    if (unitOf(given) === 'reps') return whole(total, 1, 99999) !== null || fail(id('total'), total === '' ? text.textNoScore : text.textBadExtra);
    if (whole(rounds, 0, 999) === null) return fail(id('rounds'), text.textBadRounds);
    if (last === 'total') {
      const round = roundOf(given);
      const typed = whole(extra || '0', 0, 99999);
      if (typed === null) return fail(id('extra'), text.textBadExtra);
      if (typed >= round) return fail(id('extra'), text.textOverRound);
    } else {
      for (const [i, line] of given.lines.entries()) {
        if (whole(line.done || '0', 0, countOf(line)) !== null) continue;
        fail(id('tiles'), format(text.textBadTile, line.name, countOf(line)));
        const input = document.getElementById(id(`lr${i + 1}`));
        input.setAttribute('aria-invalid', 'true');
        input.focus();
        return false;
      }
    }
    return Number(rounds) > 0 || extraOf(given) > 0 || fail(id('rounds'), text.textNoScore);
  };

  const followAhead = () => {
    const plan = ahead();
    for (const element of $$('[data-when]')) element.hidden = (element.dataset.when === 'ahead') !== plan;
  };

  // The duration of a movement is left out when every one of the EMOM lasts a minute, as on the card of the session.
  const onTile = (given, line) => said(isEmom(given) && given.lines.every((each) => each.seconds === '60') ? { ...line, count: '' } : line, true);
  // The tiles of a part: its buy-in first, then one round.
  const tilesOf = (given) => [
    ...buyInOf(given).map((line) => fill('tile', line, '.tile-name', '.tile-scheme', format(text.textBuyIn, said(line, true).replace(/(\d) (?=[a-z])/g, '$1\u00a0')))),
    ...given.lines.map((line) => fill('tile', line, '.tile-name', '.tile-scheme', onTile(given, line))),
  ];

  const drawSummary = () => {
    const date = $('#date').value;
    const day = date ? new Intl.DateTimeFormat('fr-FR', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }).format(new Date(date)) : '';
    $('[data-date]').textContent = day.charAt(0).toUpperCase() + day.slice(1);
    const list = $('[data-parts]');
    list.replaceChildren(...state.parts.map((given, p) => {
      const card = copy('part');
      const link = $('a.stretched', card);
      link.textContent = titleOf(given);
      link.addEventListener('click', (event) => {
        event.preventDefault();
        go({ step: 'time', part: p, from: 'summary' });
      });
      $('.session-head-chev strong', card).textContent = ahead() || !scored(given) ? '' : scoreOf(given);
      $('.tiles', card).replaceChildren(...tilesOf(given));
      return card;
    }));
    wireTileArrows(list);
    const words = $('[data-rpe-words]');
    words.textContent = state.rpe ? words.getAttribute(`data-rpe-${state.rpe}`) : words.dataset.none;
    $('[data-rpe-level]').textContent = state.rpe ?? '';
  };

  // Each step: what it draws when shown, what it checks when left with « Continuer », where that leads, and the step
  // before it when the history has none.
  const toRound = () => ({ step: part().lines.length > 0 ? 'round' : 'moves', part: at.part, from: at.from });
  const beforeRound = () => (part().withBuyIn ? { step: 'buyIn', part: at.part, list: 'buyIn' } : { step: 'time', part: at.part });
  const STEPS = {
    type: {
      show: () => {
        const title = $('h1', section('type'));
        title.dataset.first ??= title.textContent;
        title.textContent = at.part > 0 ? text.textThen : title.dataset.first;
      },
      // The first part leaves the flow; the next ones come from « Une autre partie ? ».
      before: () => (at.part > 0 ? { step: 'parts' } : null),
    },
    time: {
      show: () => {
        for (const element of $$('[data-for]', section('time'))) element.hidden = element.dataset.for !== part().type;
        // The duration last: its change reads the whole step.
        $('#st-times').value = part().times;
        $('#st-buy-in').checked = part().withBuyIn;
        put('st-duration', part().duration);
      },
      leave: () => {
        const times = whole($('#st-times').value, 1, 10);
        if (times === null) return fail('st-times', text.textTimes);
        part().times = String(times);
        return true;
      },
      next: () => (part().withBuyIn ? { step: 'buyIn', part: at.part, list: 'buyIn', from: at.from } : toRound()),
      before: () => ({ step: 'type', part: at.part }),
    },
    buyIn: {
      show: drawLines,
      leave: () => part().buyIn.length > 0 || fail('st-buyIn', text.textEmpty),
      next: () => toRound(),
      before: () => ({ step: 'time', part: at.part }),
    },
    moves: {
      show: () => {
        search.value = '';
        const { linesText, buyInText, emomText } = $('#st-chosen-h').dataset;
        $('#st-chosen-h').textContent = isEmom(part()) ? emomText : at.list === 'buyIn' ? buyInText : linesText;
        $('[data-chosen] ul').replaceChildren(...linesOf(at).map((line, i) => {
          const item = fill('pick', line, '.pick-name', '.pick-note', said(line));
          $('a', item).addEventListener('click', (event) => {
            event.preventDefault();
            go({ step: 'figures', part: at.part, list: at.list, line: i });
          });
          return item;
        }));
        $('[data-chosen-next]').hidden = linesOf(at).length === 0;
        filter();
      },
      // From the list, back to it; else on to it.
      next: () => (at.back ? null : { step: stepOf(at), part: at.part, list: at.list, from: at.from }),
      before: () => (at.list === 'buyIn' || part().lines.length > 0 ? { step: stepOf(at), part: at.part, list: at.list } : beforeRound()),
    },
    figures: { show: openFigures, leave: keepFigures, next: () => null, before: () => ({ step: 'moves', part: at.part, list: at.list }) },
    round: {
      show: () => {
        const title = $('h1', section('round'));
        title.dataset.amrap ??= title.textContent;
        title.textContent = isEmom(part()) ? text.textEmom : title.dataset.amrap;
        drawLines();
      },
      leave: () => {
        const problem = problemOf(part());
        return problem === null || fail(...problem);
      },
      next: () => ({ step: at.from ?? 'parts' }),
      before: () => beforeRound(),
    },
    // Every part entered, in order, as in « Séances »: each is corrected, moved or removed.
    parts: {
      show: () => {
        const list = $('[data-listed]');
        list.replaceChildren(...state.parts.map((given, p) => {
          const card = copy('listed');
          const link = $('a.stretched', card);
          link.textContent = titleOf(given);
          link.addEventListener('click', (event) => {
            event.preventDefault();
            go({ step: 'time', part: p, from: 'parts' });
          });
          const menu = $('summary', card);
          menu.setAttribute('aria-label', format(menu.dataset.label, titleOf(given)));
          for (const button of $$('[data-move]', card)) {
            const to = p + Number(button.dataset.move);
            button.disabled = to < 0 || to >= state.parts.length;
            button.addEventListener('click', () => {
              state.parts.splice(to, 0, ...state.parts.splice(p, 1));
              relistParts(to);
            });
          }
          $('[data-remove]', card).addEventListener('click', () => {
            state.parts.splice(p, 1);
            // With nothing left, the choice of a type starts again.
            if (state.parts.length === 0) {
              replace({ step: 'type', part: 0 });
              changed();
            } else relistParts(Math.min(p, state.parts.length - 1));
          });
          $('.tiles', card).replaceChildren(...tilesOf(given));
          return card;
        }));
        wireTileArrows(list);
        $('[data-add-part]').hidden = state.parts.length >= Number(text.maxParts);
      },
      next: () => ({ step: 'end' }),
      before: () => ({ step: 'round', part: state.parts.length - 1 }),
    },
    end: {
      show: () => {
        $('[data-scores]').replaceChildren(...state.parts.flatMap((given, p) => (scored(given) ? [drawScore(given, p)] : [])));
        wireTileArrows($('[data-scores]'));
      },
      leave: () => {
        if ($('#date').value === '') return fail('date', text.textNoDate);
        return ahead() || state.parts.every((given, p) => !scored(given) || checkScore(given, p));
      },
      next: () => ({ step: at.from ?? (ahead() ? 'summary' : 'rpe') }),
      before: () => ({ step: 'parts' }),
    },
    rpe: { next: () => ({ step: 'summary' }), before: () => ({ step: 'end' }) },
    summary: { show: drawSummary, before: () => ({ step: ahead() ? 'end' : 'rpe' }) },
  };

  const relistParts = (focus) => {
    STEPS.parts.show();
    changed();
    ($$('[data-listed] summary')[focus] ?? $('[data-add-part]')).focus();
  };

  // A step of the history may speak of a part or a line that is gone.
  const possible = (to) => {
    if (!STEPS[to?.step] || (to.step !== 'type' && state.parts.length === 0)) return { step: 'type', part: 0 };
    // The type of a part to come is asked for the next place only.
    if (to.step === 'type') return { step: 'type', part: Math.min(to.part ?? 0, state.parts.length) };
    // A part that is gone: the next one is the part to add.
    if (['time', 'buyIn', 'moves', 'figures', 'round'].includes(to.step) && !state.parts[to.part]) return { step: 'type', part: state.parts.length };
    if (to.list === 'buyIn' && !state.parts[to.part].withBuyIn) return { step: 'time', part: to.part };
    if (to.step === 'figures' && to.line !== undefined && !linesOf(to)[to.line]) return { step: stepOf(to), part: to.part, list: to.list };
    if (['parts', 'end', 'rpe', 'summary'].includes(to.step)) {
      for (const [p, each] of state.parts.entries()) {
        if (each.withBuyIn && each.buyIn.length === 0) return { step: 'buyIn', part: p, list: 'buyIn' };
        if (problemOf(each) !== null) return { step: 'round', part: p };
      }
    }
    return to;
  };

  const eyebrow = () => {
    const given = part();
    const count = state.parts.length === 1 ? text.textPartsOne : format(text.textPartsOther, state.parts.length);
    const last = at.step === 'parts' || (at.step === 'end' && state.parts.length > 1) ? [count] : at.step === 'end' ? state.parts.map(titleOf) : at.step === 'summary' ? [] : [format(text.textPart, at.part + 1), ...(at.step !== 'type' && given ? [typeName(given.type)] : [])];
    return [text.textFlow, ...last].join(' · ');
  };

  const show = (to, focus = true) => {
    // A part given a type and nothing more, then left, is not kept.
    if (to?.step === 'parts') while (state.parts.length > 0 && !started(state.parts.at(-1))) state.parts.pop();
    at = possible(to);
    // The figures belong to the tiles they were opened from.
    state.at = at.step === 'figures' ? { step: at.line === undefined ? 'moves' : stepOf(at), part: at.part, list: at.list } : at;
    const now = section(at.step);
    for (const each of $$(':scope > section[data-step]')) each.hidden = each !== now;
    const line = $('[data-eyebrow]', now);
    if (line && at.step !== 'rpe') line.textContent = eyebrow();
    clear(now);
    followAhead();
    STEPS[at.step].show?.();
    window.scrollTo(0, 0);
    if (focus) $('h1', now).focus({ preventScroll: true });
    if (state.parts.length > 0) changed();
  };
  const depth = () => history.state?.depth ?? 0;
  const go = (to) => {
    history.pushState({ flow: to, depth: depth() + 1 }, '');
    show(to);
  };
  const replace = (to, focus) => {
    history.replaceState({ flow: to, depth: depth() }, '');
    show(to, focus);
  };
  window.addEventListener('popstate', (event) => {
    if (event.state?.flow) show(event.state.flow);
  });
  const goBack = () => {
    if (depth() > 0) history.back();
    else replace(STEPS[at.step].before());
  };

  // Only « Continuer » checks: going back never asks for anything.
  const next = () => {
    clear(section(at.step));
    if (STEPS[at.step].leave && STEPS[at.step].leave() !== true) return;
    write();
    const to = STEPS[at.step].next();
    changed();
    if (to) go(to);
    else goBack();
  };

  form.addEventListener('click', (event) => {
    const on = (selector) => event.target.closest(selector);
    if (on('[data-back]')) {
      // From the first step, the arrow leaves the flow by its link.
      if (depth() === 0 && STEPS[at.step].before() === null) return;
      event.preventDefault();
      goBack();
    } else if (on('[data-next]')) {
      next();
    } else if (on('[data-skip]')) {
      for (const radio of $$('input[name="Rpe"]')) radio.checked = false;
      state.rpe = null;
      next();
    } else if (on('[data-type]')) {
      event.preventDefault();
      const { type } = on('[data-type]').dataset;
      if (state.parts[at.part]?.type !== type) state.parts[at.part] = newPart(type);
      go({ step: 'time', part: at.part });
    } else if (on('[data-add-part]')) {
      go({ step: 'type', part: state.parts.length });
    } else if (on('[data-add-move]')) {
      go({ step: 'moves', part: at.part, list: at.list, back: true });
    } else if (on('[data-jump]')) {
      event.preventDefault();
      const heading = $(on('[data-jump]').getAttribute('href'));
      heading.scrollIntoView();
      heading.focus({ preventScroll: true });
    } else if (on('[data-group] a.pick')) {
      event.preventDefault();
      if (lineCount(part()) >= Number(text.maxLines)) fail('st-q', text.textFull);
      else go({ step: 'figures', part: at.part, list: at.list, id: on('a.pick').dataset.id });
    } else if (on('[data-create]')) {
      const asked = search.value.trim();
      const name = asked.charAt(0).toUpperCase() + asked.slice(1);
      if (lineCount(part()) >= Number(text.maxLines)) fail('st-q', text.textFull);
      else if (name.length < Number(text.nameMin) || name.length > Number(text.nameMax)) fail('st-q', text.textName);
      else go({ step: 'figures', part: at.part, list: at.list, name });
    } else if (on('[data-open]')) {
      event.preventDefault();
      go({ step: on('[data-open]').dataset.open, from: 'summary' });
    }
  });

  // What is typed is kept as it is typed, so that going back loses nothing.
  const collect = () => {
    if (at.step === 'time') {
      part().duration = $('#st-duration').value;
      part().times = $('#st-times').value.trim();
      part().withBuyIn = $('#st-buy-in').checked;
    }
    const date = $('#date');
    state.date = date.value === date.defaultValue ? null : date.value;
    state.rpe = $('input[name="Rpe"]:checked')?.value || null;
    state.notes = $('#notes').value;
    changed();
  };
  for (const type of ['input', 'change']) {
    form.addEventListener(type, (event) => {
      collect();
      if (event.target.id === 'date') followAhead();
    });
  }
  // Enter continues, as it would send a form; it must not send this one before its summary.
  form.addEventListener('keydown', (event) => {
    if (event.key !== 'Enter' || event.isComposing || !event.target.matches('input')) return;
    event.preventDefault();
    if (at.step === 'moves' || at.step === 'summary') event.target.blur();
    else next();
  });

  // --- Opening ----------------------------------------------------------------------------------------------------

  const read = (json) => {
    try {
      const given = JSON.parse(json);
      return Array.isArray(given?.parts) && given.parts.length > 0 ? { ...empty(), ...given, parts: given.parts.map((each) => ({ ...newPart(each.type), ...each })) } : null;
    } catch {
      return null;
    }
  };
  const take = (given) => {
    state = given;
    if (state.date) $('#date').value = state.date;
    $('#notes').value = state.notes;
    for (const radio of $$('input[name="Rpe"]')) radio.checked = state.rpe !== null && radio.value === String(state.rpe);
  };

  // The step and the place of a field the server refused, by the id it has in the session form.
  const refusedAt = (field) => {
    const [, number, rest] = /^p(\d+)-(.+)$/.exec(field) ?? [];
    if (!number) return field === 'date' ? [{ step: 'end' }, 'date'] : [{ step: 'summary' }, 'notes'];
    const p = Number(number) - 1;
    const line = /^mv(\d+)-/.exec(rest);
    if (line && state.parts[p]) {
      // The buy-in is posted before the round.
      const before = buyInOf(state.parts[p]).length;
      const posted = Number(line[1]) - 1;
      const to = posted < before ? { step: 'figures', part: p, list: 'buyIn', line: posted } : { step: 'figures', part: p, line: posted - before };
      if (rest.endsWith('-int')) return [to, 'st-seconds'];
      return [to, rest.includes('-q') && linesOf(to)[to.line]?.load === 'barbell' ? 'st-barbell' : 'st-n'];
    }
    if (rest.startsWith('lr')) return [{ step: 'end' }, `st-p${number}-tiles`];
    if (rest === 'totalreps') return [{ step: 'end' }, `st-p${number}-total`];
    if (rest === 'rounds' || rest === 'reps') return [{ step: 'end' }, `st-p${number}-${state.parts[p] && unitOf(state.parts[p]) === 'reps' ? 'total' : rest === 'reps' ? 'extra' : 'rounds'}`];
    if (rest === 'times') return [{ step: 'time', part: p }, 'st-times'];
    if (rest === 'dur-min' || rest === 'count') return [{ step: 'time', part: p }, 'st-duration'];
    return [{ step: 'round', part: p }, 'st-round'];
  };
  const ORDER = ['type', 'time', 'buyIn', 'round', 'moves', 'figures', 'parts', 'end', 'rpe', 'summary'];

  const start = () => {
    const refused = $$('[data-refused] li').map((said) => ({ said: said.textContent, field: said.dataset.field }));
    const back = text.steps ? read(text.steps) : null;
    if (back) {
      take(back);
      const places = refused.map(({ said: message, field }) => [...refusedAt(field), message]);
      const key = ([to]) => (to.part ?? 99) * 100 + ORDER.indexOf(to.step);
      places.sort((a, b) => key(a) - key(b));
      const [first] = places;
      replace(first?.[0] ?? { step: 'summary' });
      for (const [to, id, message] of places) if (JSON.stringify(to) === JSON.stringify(first[0])) fail(id, message);
      return;
    }
    const kept = correcting() ? null : read(localStorage.getItem(KEY));
    if (!kept) {
      replace({ step: 'type', part: 0 }, false);
      return;
    }
    take(kept);
    // Reloaded, the page is where it was; opened again, it says that the entry goes on.
    const reloaded = history.state?.flow;
    replace(reloaded ?? state.at, false);
    if (reloaded) return;
    const notice = copyOf('draft');
    $('[data-draft-discard]', notice).addEventListener('click', () => {
      drafting = false;
      localStorage.removeItem(KEY);
      history.replaceState(null, '');
      location.reload();
    });
    form.before(notice);
  };
  window.addEventListener('DOMContentLoaded', start);

  return {
    // What the list of the outbox says of the session.
    detail: () => [when($('#date').value), state.parts.map((each) => typeName(each.type)).join(' + ')].join(' · '),
    snapshot: () => ({ steps: JSON.stringify({ ...state, date: $('#date').value }) }),
    // A session not sent yet, opened from that list: on its summary. It leaves the draft alone.
    restore: (snapshot) => {
      drafting = false;
      take(read(snapshot.steps) ?? empty());
      replace({ step: 'summary' });
    },
    done: () => {
      if (!drafting) return;
      drafting = false;
      localStorage.removeItem(KEY);
    },
  };
})();
