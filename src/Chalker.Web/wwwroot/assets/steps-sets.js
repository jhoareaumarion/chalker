// The sets of a movement, one row each (#769, #795): a page of steps.js, in a Renfo being entered as in a session being
// corrected. `typed` is the movement as it will be, kept when the page is left by its button.
const setsPage = ({ text, $, $$, section, copy, whole, at, state, fail, clear, fill, linesOf, isRenfo, numberOf, alike }) => {
  // A rest is taken after each set: one duration, as many times as the movement with the most sets.
  const follow = (part) => {
    if (!part?.bySets) return;
    const { lines } = part.blocks[0];
    const most = Math.max(0, ...lines.filter((line) => line.rows).map((line) => line.rows.length));
    for (const line of lines) if (most > 0 && line.rests && alike(line.rests)) line.rests = Array(most).fill(line.rests[0]);
  };
  // `typed` is the movement as it will be, kept on « OK »; `last` is the set touched last, the one to copy.
  let typed = null;
  let last = 0;
  let open = false;
  const setsRoot = section('sets');
  const listRoot = $('[data-set-rows]', setsRoot);
  const CLOSED = ['dumbbell', 'kettlebell', 'box'];
  const pairable = () => typed.cols.includes('kg') && (['dumbbell', 'kettlebell'].includes(typed.load) || typed.rows.some((row) => row.pair));
  const startOf = (unit) => (unit === 'reps' ? '10' : unit === 's' ? '45' : typed.load ? $(`[data-of="${typed.load}"]`).dataset.start ?? '' : '');
  const followSpread = () => {
    const button = $('[data-spread]', setsRoot);
    last = Math.min(last, typed.rows.length - 1);
    button.hidden = typed.cols.every((_, c) => alike(typed.rows.map((row) => row.v[c])));
    $('span', button).textContent = format(button.dataset.text, last + 1);
  };
  const cellOf = (row, i, unit, c) => {
    // A standard load is picked, as everywhere; the one saved off the list stays a choice (#97).
    const listed = ['kg', 'cm'].includes(unit) && CLOSED.includes(typed.load) && (unit === 'cm') === (typed.load === 'box');
    const cell = copy(listed ? 'edit-set-pick' : 'edit-set-cell');
    const field = $('input, select', cell);
    if (listed) {
      const values = $$(`[data-of="${typed.load}"] input[type="radio"]:not([id$="-own"])`).map((radio) => radio.value);
      const own = [row.was?.[c], row.v[c]].filter((value) => value && !values.includes(value));
      for (const value of ['', ...new Set([...values, ...own])].sort((one, other) => numberOf(one || 0) - numberOf(other || 0))) field.add(new Option(value || '–', value));
    } else field.inputMode = unit === 'reps' ? 'numeric' : 'decimal';
    field.value = row.v[c];
    field.setAttribute('aria-label', format(field.dataset.label, i + 1, { kg: text.textLoad, cm: text.textHeight }[unit] ?? unit));
    $('.unit', cell).textContent = unit;
    field.addEventListener('focus', () => {
      last = i;
      followSpread();
    });
    for (const type of ['input', 'change']) {
      field.addEventListener(type, () => {
        row.v[c] = field.value.trim().replace('.', ',');
        if (field.hasAttribute('aria-invalid')) clear(setsRoot);
        last = i;
        followSpread();
      });
    }
    return [...cell.childNodes];
  };
  const drawRows = () => {
    listRoot.replaceChildren(...typed.rows.map((row, i) => {
      const item = copy('edit-set');
      $('.set-edit-i', item).textContent = String(i + 1);
      const drop = $('[data-drop]', item);
      drop.before(...typed.cols.flatMap((unit, c) => cellOf(row, i, unit, c)));
      const words = format(drop.dataset.label, i + 1);
      drop.setAttribute('aria-label', words);
      drop.title = words;
      drop.disabled = typed.rows.length === 1;
      if (typed.warmSets && text.textWarmSet) {
        const mark = copy('edit-set-warm');
        const box = $('input', mark);
        box.checked = row.warm === true;
        box.setAttribute('aria-label', format(box.dataset.label, i + 1));
        box.addEventListener('change', () => { row.warm = box.checked; });
        item.append(mark);
      }
      drop.addEventListener('click', () => {
        typed.rows.splice(i, 1);
        if (i < last) last -= 1;
        clear(setsRoot);
        drawRows();
        $$('[data-drop]', listRoot)[Math.min(i, typed.rows.length - 1)].focus();
      });
      return item;
    }));
    $('[data-new-set]', setsRoot).disabled = typed.rows.length >= Number(text.maxSets);
    const pair = $('#st-set-pair');
    pair.closest('label').hidden = !pairable();
    pair.checked = typed.rows.every((row) => row.pair);
    followSpread();
  };
  const focusSet = (i) => $('input, select', listRoot.children[i]).focus();
  const show = () => {
    const { part: p, line, id, name } = at();
    const part = state().parts[p];
    last = 0;
    if (line !== undefined) typed = structuredClone(linesOf(at())[line]);
    else {
      const tile = id ? $(`[data-group] a[data-id="${CSS.escape(id)}"]`) : null;
      const { count = 'reps', load = '', figure = 'neutral', name: known = name } = tile?.dataset ?? {};
      typed = { id: id ?? `new:${name}`, name: known, figure, load, countedIn: count, takesReps: count === 'reps', series: '1', done: '', cols: [] };
      typed.cols = colsOf(count === 'reps' ? 'reps' : 's');
      // As many sets as the movements beside it.
      const beside = part.blocks[0].lines.find((each) => each.rows);
      typed.rows = Array.from({ length: beside?.rows.length ?? 3 }, () => ({ v: typed.cols.map(startOf), pair: false }));
    }
    // A set saved with nothing on it may stay so.
    open = typed.rows.some((row) => row.v.every((value) => value === ''));
    // The time to hold a load of a planned Renfo is said, not typed (#714).
    $('[data-hold]', setsRoot).hidden = !typed.hold;
    const slot = $('#st-slot');
    slot.closest('.field').hidden = typed.slot == null;
    slot.value = typed.slot ?? '';
    $('[data-movement]', setsRoot).textContent = typed.name;
    $('[data-movement-figure]', setsRoot).replaceChildren($('svg', fill('pick', typed, '.pick-name')));
    $('[data-way]', setsRoot).hidden = !typed.takesReps || !['reps', 's'].includes(typed.cols[0]) || !isRenfo(part);
    for (const radio of $$('input[name="st-way"]')) radio.checked = radio.value === typed.cols[0];
    drawRows();
  };
  // A movement in reps has its load or its height beside them; one in time, its load alone.
  const colsOf = (way, { load } = typed) => (way === 's' ? ['s', ...(load === 'box' ? [] : ['kg'])] : ['reps', ...(load ? [load === 'box' ? 'cm' : 'kg'] : [])]);
  const leave = () => {
    const wrong = (i, c, message) => {
      fail('st-set', message);
      const field = $$('input, select', listRoot.children[i])[c];
      field.setAttribute('aria-invalid', 'true');
      field.focus();
      return false;
    };
    for (const [i, row] of typed.rows.entries()) {
      for (const [c, unit] of typed.cols.entries()) {
        const value = row.v[c];
        if (value === '') continue;
        if (unit === 'reps' && whole(value, 1, 999) === null) return wrong(i, c, text.textBadReps);
        const most = { kg: 500, cm: 200 }[unit] ?? 99999;
        if (unit !== 'reps' && !(/^\d{1,5}(,\d{1,2})?$/.test(value) && numberOf(value) > 0 && numberOf(value) <= most)) return wrong(i, c, unit === 'kg' ? text.textBadLoad : text.textBadNumber);
      }
      if (!open && (row.v.every((value) => value === '') || (row.v[0] === '' && !row.was))) return wrong(i, 0, typed.cols[0] === 'reps' ? text.textBadReps : text.textBadNumber);
    }
    if (typed.slot != null) {
      const slot = whole($('#st-slot').value, Number($('#st-slot').closest('[data-stepper]').dataset.min), Number($('#st-slot').closest('[data-stepper]').dataset.max));
      if (slot === null) return fail('st-slot', text.textBadSlot);
      typed.slot = String(slot);
    }
    typed.count = typed.cols[0];
    const lines = linesOf(at());
    if (at().line === undefined) lines.push(typed);
    else lines[at().line] = typed;
    return true;
  };
  $('[data-new-set]', setsRoot).addEventListener('click', () => {
    const { v, pair } = typed.rows.at(-1);
    typed.rows.push({ v: [...v], pair });
    drawRows();
    focusSet(typed.rows.length - 1);
  });
  $('[data-spread]', setsRoot).addEventListener('click', () => {
    const { v } = typed.rows[last];
    for (const row of typed.rows) row.v = [...v];
    const from = last;
    drawRows();
    focusSet(from);
  });
  $('#st-set-pair').addEventListener('change', (event) => {
    for (const row of typed.rows) row.pair = event.target.checked;
  });
  for (const radio of $$('input[name="st-way"]')) {
    radio.addEventListener('change', () => {
      const before = typed.cols;
      typed.cols = colsOf(radio.value);
      // The load stays when it is said the same way.
      for (const row of typed.rows) row.v = typed.cols.map((unit, c) => (c > 0 && before.includes(unit) ? row.v[before.indexOf(unit)] : c === 0 ? startOf(unit) : ''));
      clear(setsRoot);
      drawRows();
    });
  }

  // The same movement counted once in each round, and the other way round (#795).
  const lineOf = (line) => {
    const [{ v, pair }] = line.rows;
    const of = (unit) => v[line.cols.indexOf(unit)] ?? '';
    const inTime = line.cols[0] === 's';
    const load = of(line.load === 'box' ? 'cm' : 'kg');
    return {
      ...line, rows: undefined, cols: undefined, series: '1', count: inTime ? 's' : 'reps', machine: false, max: false, done: '',
      n: of('reps') || '10', seconds: of('s') || '45',
      value: inTime ? '' : load, pair: !inTime && pair === true, kg: inTime ? load : '', kgPair: inTime && pair === true,
    };
  };
  const rowsOf = (line, count) => {
    const inTime = line.count === 's';
    const cols = colsOf(inTime ? 's' : 'reps', line);
    const v = cols.map((unit) => ({ reps: line.n, s: line.seconds }[unit] ?? (inTime ? line.kg : line.value) ?? ''));
    return { ...line, cols, rows: Array.from({ length: count }, () => ({ v: [...v], pair: (inTime ? line.kgPair : line.pair) === true })) };
  };

  return { show, leave, follow, lineOf, rowsOf };
};
