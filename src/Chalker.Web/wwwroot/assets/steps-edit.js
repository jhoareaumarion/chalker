// A saved session corrected in the steps (#767, ADR 0054, mockups modifier-mix-*). The session is in the middle: each page
// opens from it or from the page of one part, and « OK » comes back there, never to a next step. One save sends everything.
// steps.js, which runs after this file, holds the state and the pages it shares with a new session, and hands them over.
const correctSteps = (flow) => {
  const { form, text, $, $$, section, copy, draw, whole, clock, kgText, at, state, go, replace, depth, fail, clear, changed } = flow;
  const { inBlocks, isForce, isRenfo, isRest, isText, isForTime, isEmom, inTurn, emomSeconds, warmSaid, isMax, scored, soleStep, soleRounds, titleOf, typeName, scoreOf, said, forceLine, maxOf, loadUnit, buyInOf, numberOf, alike, linesIn, lineCount, forceSets, newBlock } = flow;
  // A plan whose day has come opens on the date and the score, then the RPE, and is done once saved (#768).
  const validating = text.edit === 'validate';
  const planned = text.edit === 'plan';
  const PARTS = '#parties';

  // --- What is sent -----------------------------------------------------------------------------------------------

  const SCORE = /^(TotalReps|Outcome|RepsMissing|RepsAtCap|TimeMin|TimeSec|Rounds|ExtraReps|LastRoundState|LastRound\[\d+\])$/;
  const keyOf = (part) => ({ shape: JSON.stringify(flow.shapeOf(part)), score: JSON.stringify(flow.scoreFieldsOf(part)) });
  const reshaped = (part) => !part.key || part.key.shape !== keyOf(part).shape;
  // The score of a plan is always what the page says: what was read holds none.
  const rescored = (part) => validating || !part.key || part.key.score !== keyOf(part).score;
  // A part that was not touched goes back as it was read; one whose score alone changed, with its movements as read.
  const fieldsOf = (part) => {
    if (reshaped(part)) return [...flow.shapeOf(part), ...flow.scoreFieldsOf(part)];
    return rescored(part) ? [...part.fields.filter(([name]) => !SCORE.test(name)), ...flow.scoreFieldsOf(part)] : part.fields;
  };

  const opened = () => {
    // None when the session was changed elsewhere into one the steps cannot show: what was typed is then all there is.
    const saved = flow.read(text.session) ?? flow.empty();
    for (const part of saved.parts) part.key = keyOf(part);
    return { ...saved, version: $('input[name="Version"]').value, at: { step: 'edit' } };
  };
  const digest = (given) => JSON.stringify([given.parts.map(fieldsOf), given.date, given.rpe || null, given.notes]);
  const origin = digest(opened());
  const dirty = () => digest(state()) !== origin;

  // --- Where the pages lead ---------------------------------------------------------------------------------------

  // « OK » and the arrow of a detail lead to the page it was opened from, however many pages were gone through.
  let touched = null;
  const home = () => {
    const back = history.state?.home;
    if (validating && ['end', 'rpe'].includes(at().step)) {
      if (at().step === 'rpe') replace({ step: 'end' });
      // The first page of « Valider »: the arrow leaves.
      else $('[data-band] [data-leave]').click();
      return;
    }
    if (back !== undefined && back < depth()) history.go(back - depth());
    // The first page of this visit, such as one that says what was refused.
    else if (['edit', 'part', 'end', 'type'].includes(at().step) || soleStep(state().parts[at().part])) replace({ step: 'edit' });
    else replace({ step: 'part', part: at().part });
  };
  const finish = () => {
    if (validating && at().step === 'end') {
      // Moved to later, the plan stays one: there is no RPE to give.
      if (!flow.ahead()) go({ step: 'rpe' });
      else if (ready()) form.requestSubmit();
      return;
    }
    if (['figures', 'series', 'sets'].includes(at().step) || (at().step === 'rest' && at().line !== undefined)) {
      const lines = flow.linesOf(at());
      touched = lines[at().line ?? lines.length - 1];
      followSets(state().parts[at().part]);
    }
    home();
  };
  // A page of the history may speak of a part or a line that is gone.
  const place = (to) => {
    const part = state().parts[to?.part];
    if (to?.step === 'end') return to;
    if (to?.step === 'rpe') return { step: validating && !flow.ahead() ? 'rpe' : 'end' };
    if (to?.step === 'type') return { step: 'type', part: state().parts.length };
    if (!part || !to || to.step === 'edit') return { step: 'edit' };
    const own = { step: soleStep(part) ?? 'part', part: to.part };
    if (soleStep(part) || to.step === 'part') return own;
    const block = part.blocks[to.block ?? 0];
    if (['time', 'every'].includes(to.step)) return isRenfo(part) ? own : { ...to, step: part.every ? 'every' : 'time' };
    if (isForce(part) ? !['moves', 'series'].includes(to.step) : !['moves', 'figures', 'sets', 'rest'].includes(to.step)) return own;
    if ((inBlocks(part) || isForce(part)) && !block) return own;
    if (to.step === 'series' && !block.lift) return own;
    if (to.step === 'moves' || isForce(part)) return to.line !== undefined && !flow.linesOf(to)[to.line] ? own : to;
    // A movement has the page its sets ask for (#769).
    if (to.line === undefined) return { ...to, step: part.bySets ? 'sets' : 'figures' };
    const line = flow.linesOf(to)[to.line];
    return line ? { ...to, step: line.rests ? 'rest' : line.rows ? 'sets' : 'figures' } : own;
  };
  // Where the steps of a new session would say what is wrong, as the page that holds it here.
  const placeOf = ([to, id]) => {
    if (to.step === 'summary') return [{ step: 'edit' }, id];
    if (to.step === 'parts') return [{ step: 'edit' }, 'st-parts'];
    if (to.step === 'time' && place(to).step === 'every') return [place(to), id === 'st-duration' ? 'st-count' : 'st-every'];
    if (to.step === 'figures') {
      const { step } = place(to);
      return [to, { rest: 'st-rest', sets: 'st-set' }[step] ?? id];
    }
    if (!['round', 'lift', 'buyIn'].includes(to.step)) return [to, id];
    return [{ step: 'part', part: to.part }, id === 'st-rounds' ? `st-b${(to.block ?? 0) + 1}-rounds` : id === 'st-words' ? id : 'st-part'];
  };
  const problemOf = (part) => {
    if (part.withBuyIn && part.buyIn.length === 0) return ['st-part', text.textEmpty];
    const problem = flow.problemOf(part);
    if (problem === null) return null;
    const [id, message, block] = problem;
    return [id === 'st-rounds' ? `st-b${(block ?? 0) + 1}-rounds` : id === 'st-text' ? id : 'st-part', message];
  };

  // --- The session ------------------------------------------------------------------------------------------------

  const unbroken = (words) => words.replace(/(\d) (?=[a-z×])/g, '$1\u00a0').replace(/× (?=\d)/g, '×\u00a0');
  // « 15 Wall ball – 9 kg », « Echo bike – 15 cal », as the page of the session says them.
  const nameOf = (line) => (line.rests ? typeName('rest') : line.name);
  const wordsOf = (line, dashed) => {
    if (line.rests || line.rows || Number(line.series ?? 1) > 1) return unbroken([nameOf(line), said(line, false, dashed)].filter(Boolean).join(' – '));
    const load = line.load && line.value ? `${line.value} ${loadUnit(line.load)}${line.pair ? ' ×2' : ''}` : '';
    const first = line.max ? `${text.textMax} ${line.name}` : line.count === 'reps' ? `${line.n} ${line.name}`
      : `${line.name} – ${line.count === 's' ? clock(Number(line.seconds)) : `${line.n} ${line.count}`}`;
    const held = line.count === 's' && line.kg ? `${line.kg} kg${line.kgPair ? ' ×2' : ''}` : '';
    return unbroken([first, load, held].filter(Boolean).join(' – '));
  };
  const roundsOf = (block) => {
    const rounds = whole(block.rounds, 1, 99) ?? 1;
    return format(rounds === 1 ? text.textBlockOne : text.textBlockOther, rounds);
  };
  const listOf = (title, lines, dashed) => {
    const list = document.createElement('ul');
    list.className = 'movement-lines';
    list.append(...lines.map((line) => {
      const item = copy('edit-line');
      draw(item, line);
      $('.line-body', item).textContent = wordsOf(line, dashed);
      return item;
    }));
    if (!title) return [list];
    const heading = document.createElement('h3');
    heading.className = 'label';
    heading.textContent = title;
    return [heading, list];
  };
  const liftOf = ({ lift, lines }) => {
    const head = copy('edit-lift');
    draw(head, lift);
    $('h3', head).textContent = lift.name;
    flow.sayMax($('.lift-max', head), lift);
    const sets = document.createElement('ol');
    sets.className = 'sets-view';
    sets.append(...lines.map((line) => {
      const item = document.createElement('li');
      item.textContent = format(text.textSetGroup, line.sets, line.reps, format(text.textKg, line.load)) + (line.pct ? ` · ${format(text.textSetAsked, line.pct)}` : '') + warmSaid(line);
      return item;
    }));
    return [head, sets];
  };
  const wordsIn = (part) => {
    if (!part.words?.trim()) return [];
    const words = document.createElement('p');
    words.className = 'muted prewrap';
    words.textContent = part.words.trim();
    return [words];
  };
  const everySaid = (part) => format(text.textEvery, part.count, clock(Number(part.every)));
  const bodyOf = (part) => {
    const every = document.createElement('p');
    every.className = 'muted num';
    every.textContent = part.every ? everySaid(part) : '';
    return [...(part.every ? [every] : []), ...movesOf(part), ...wordsIn(part)];
  };
  const movesOf = (part) => {
    if (isRest(part)) return [];
    if (isText(part)) {
      const words = document.createElement('p');
      words.className = 'prewrap';
      words.textContent = part.text;
      return [words];
    }
    if (isForce(part)) return part.blocks.filter((block) => block.lift).flatMap(liftOf);
    if (inBlocks(part)) {
      const blocks = part.blocks.filter((block) => block.lines.length > 0);
      const plain = blocks.length === 1 && (whole(blocks[0].rounds, 1, 99) === 1 || (isRenfo(part) && soleRounds(part) > 1));
      return blocks.flatMap((block, b) => listOf(plain ? '' : b === 0 ? roundsOf(block) : format(text.textBlockThen, roundsOf(block)), block.lines, part.attempt));
    }
    const buyIn = buyInOf(part);
    if (lineCount(part) === 0) return [];
    return buyIn.length === 0 ? listOf('', part.lines, part.attempt)
      : [...listOf(text.textBuyInHead, buyIn), ...listOf(isMax(part) ? text.textThenRound : text.textARound, part.lines)];
  };

  const hasScores = () => !planned && state().parts.some(scored);
  const drawScores = () => {
    const band = $('[data-band-scores]');
    const items = planned || validating ? [] : state().parts.flatMap((part) => {
      const scores = scored(part) ? [scoreOf(part)] : isForce(part) ? part.blocks.filter((block) => block.lift && block.lines.length > 0).map((block) => {
        const top = block.lines.reduce((best, line) => (flow.kilos(line.load) > flow.kilos(best.load) ? line : best));
        return `${block.lift.name} ${format(text.textKg, top.load)}`;
      }) : [];
      return scores.length > 0 ? [[part, scores]] : [];
    });
    $('.score-hero', band).replaceChildren(...items.map(([part, scores]) => {
      const item = copy('edit-score');
      const kind = $('.score-kind', item);
      if (items.length > 1) kind.textContent = titleOf(part);
      else kind.remove();
      const said = $('.num', item);
      said.textContent = scores.join(', ');
      if (scored(part) && part.key && rescored(part)) said.append(' ', copy('edit-tag'));
      return item;
    }));
    const chip = $('[data-chip]', band);
    const { rpe } = state();
    chip.hidden = planned || validating || !rpe;
    chip.className = `rpe-chip rpe-${rpe} num`;
    chip.textContent = rpe ? format(chip.dataset.chip, rpe) : '';
    band.hidden = items.length === 0 && chip.hidden;
  };

  const drawCards = () => {
    $('[data-cards]').replaceChildren(...state().parts.map((part, p) => {
      const card = copy('edit-card');
      const title = titleOf(part);
      card.setAttribute('aria-label', title);
      $('.part-kind', card).textContent = title;
      if (part.key && reshaped(part)) $('.part-label', card).append(' ', copy('edit-tag'));
      const pen = $('[data-open-part]', card);
      pen.setAttribute('aria-label', format(text.textEditPart, title));
      pen.addEventListener('click', (event) => {
        event.preventDefault();
        go({ step: soleStep(part) ?? 'part', part: p });
      });
      const menu = $('summary', card);
      menu.parentElement.name = 'parts';
      menu.setAttribute('aria-label', format(menu.dataset.label, title));
      wireMoves(card, state().parts, p, (focus) => {
        drawSession();
        changed();
        ($$('[data-cards] summary')[focus] ?? $('[data-new-part]')).focus();
      });
      card.append(...bodyOf(part));
      return card;
    }));
    $('[data-new-part]').disabled = state().parts.length >= Number(text.maxParts);
  };
  const wireMoves = (root, list, i, then) => {
    for (const button of $$('[data-move]', root)) {
      const to = i + Number(button.dataset.move);
      button.disabled = to < 0 || to >= list.length;
      button.addEventListener('click', () => {
        list.splice(to, 0, ...list.splice(i, 1));
        then(to);
      });
    }
    $('[data-remove]', root).addEventListener('click', () => {
      list.splice(i, 1);
      then(Math.min(i, list.length - 1));
    });
  };
  const drawSession = () => {
    clear(section('edit'));
    const title = $('[data-results] .row-title');
    title.textContent = planned ? title.dataset.plan : hasScores() ? title.dataset.all : title.dataset.noScore;
    $('[data-results] [data-date]').textContent = flow.dayOf($('#date').value);
    drawScores();
    drawCards();
  };

  // --- One part ---------------------------------------------------------------------------------------------------

  const timeSaid = (part) => {
    return [isForTime(part) ? (part.withCap ? format(text.textCapSaid, part.cap) : text.textCapNone) : part.every ? everySaid(part) : format(text.textMinutes, part.duration), Number(part.times) > 1 ? format(text.textTimesDone, part.times) : ''].filter(Boolean).join(' · ');
  };
  const drawPart = () => {
    const part = state().parts[at().part];
    const root = section('part');
    clear(root);
    $('h1', root).textContent = part.attempt ?? typeName(part.type);
    $('[data-time]', root).hidden = isRenfo(part);
    $('[data-time-said]', root).textContent = timeSaid(part);
    const full = lineCount(part) >= Number(text.maxLines) || (isForce(part) && forceSets(part) >= Number(text.maxSets));
    const groups = isForce(part) ? part.blocks.map((block, b) => ({ title: block.lift?.name ?? '', lines: block.lines, block: b, lift: block.lift }))
      : part.bySets || (part.attempt && inBlocks(part)) ? [{ title: text.textMoves, lines: part.blocks[0].lines, block: 0 }]
      : inBlocks(part) ? part.blocks.map((block, b) => ({ title: format(text.textBlock, b + 1), lines: block.lines, block: b, rounds: block }))
        : [...(part.withBuyIn ? [{ title: text.textBuyInHead, lines: part.buyIn, list: 'buyIn' }] : []), { title: isEmom(part) ? (inTurn(part) ? '' : text.textMoves) : isMax(part) && part.withBuyIn ? text.textThenRound : text.textARound, lines: part.lines }];
    $('[data-groups-of]', root).replaceChildren(...groups.filter((group) => !isForce(part) || group.lift).map(({ title, lines, block, list, rounds }) => {
      const group = copy('edit-group');
      const there = { part: at().part, block, list };
      if (title) $('h2', group).textContent = title;
      else $('h2', group).remove();
      const counter = $('[data-rounds]', group);
      if (rounds) {
        for (const element of $$('*', counter)) {
          for (const attribute of [...element.attributes]) if (attribute.value.includes('{b}')) attribute.value = attribute.value.replaceAll('{b}', `b${block + 1}`);
        }
        const field = $('input', counter);
        field.value = rounds.rounds;
        field.addEventListener('input', () => { rounds.rounds = field.value.trim(); });
      } else counter.remove();
      const rows = $('[data-rows]', group);
      rows.hidden = lines.length === 0;
      rows.replaceChildren(...lines.map((line, i) => {
        const row = copy('edit-row');
        const name = isForce(part) ? forceLine(line) : nameOf(line);
        if (isForce(part)) $('svg', $('[data-open-line]', row)).remove();
        else draw($('[data-open-line]', row), line);
        $('.row-title', row).textContent = name;
        $('.mv-sum', row).textContent = isForce(part) ? format(text.textKg, line.load) : unbroken(said(line, false, part.attempt));
        $('[data-open-line]', row).addEventListener('click', (event) => {
          event.preventDefault();
          go({ ...there, step: isForce(part) ? 'series' : 'figures', line: i });
        });
        for (const button of $$('[data-label]', row)) {
          const words = format(button.dataset.label, name);
          button.setAttribute('aria-label', words);
          button.title = words;
        }
        wireMoves(row, lines, i, (focus) => {
          const b = $$('[data-groups-of] > section', root).indexOf(group);
          followSets(part);
          if (lines.length === 0) dropEmpty(part);
          drawPart();
          changed();
          const again = $$('[data-groups-of] > section', root)[b];
          (again && ($$('[data-open-line]', again)[focus] ?? $('[data-new-line]', again)) || $('[data-next]', root)).focus();
        });
        if (line === touched) {
          row.dataset.new = '';
          requestAnimationFrame(() => row.scrollIntoView({ block: 'center' }));
        }
        return row;
      }));
      const add = $('[data-new-line]', group);
      $('span', add).textContent = isForce(part) ? add.dataset.setsText : add.dataset.moveText;
      add.disabled = full;
      add.addEventListener('click', () => go({ ...there, step: isForce(part) ? 'series' : 'moves' }));
      return group;
    }));
    touched = null;
    const words = $('#st-words');
    words.closest('.field').hidden = part.words == null;
    words.value = part.words ?? '';
    words.maxLength = Number(isForce(part) ? words.dataset.noteMost : words.dataset.most);
    $('[data-words]', root).textContent = $('[data-words]', root).dataset[isForce(part) ? 'note' : 'text'];
    const warm = $('#st-warm');
    if (warm) {
      warm.closest('.field').hidden = !isRenfo(part) && part.warm == null;
      warm.checked = part.warm === true;
    }
    $('[data-alone-hint]', root).hidden = !isMax(part);
    const more = $('[data-new-group]', root);
    more.hidden = part.bySets || Boolean(part.attempt) || (!inBlocks(part) && !isForce(part));
    more.disabled = full || part.blocks.length >= Number(text.maxLines);
    $('span', more).textContent = isForce(part) ? more.dataset.lift : more.dataset.block;
  };
  // A lift or a block left with nothing in it goes, unless the part has no other.
  const dropEmpty = (part) => {
    if (!part) return;
    const kept = part.blocks.filter((block) => block.lines.length > 0);
    if (kept.length > 0) part.blocks = kept;
  };

  // --- The sets of a movement, one by one (#769) ------------------------------------------------------------------

  // A rest is taken after each set: one duration, as many times as the movement with the most sets.
  const followSets = (part) => {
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
  const openSets = () => {
    const { part: p, line, id, name } = at();
    const part = state().parts[p];
    last = 0;
    if (line !== undefined) typed = structuredClone(flow.linesOf(at())[line]);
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
    $('[data-movement-figure]', setsRoot).replaceChildren($('svg', flow.fill('pick', typed, '.pick-name')));
    $('[data-way]', setsRoot).hidden = !typed.takesReps || !['reps', 's'].includes(typed.cols[0]) || !isRenfo(part);
    for (const radio of $$('input[name="st-way"]')) radio.checked = radio.value === typed.cols[0];
    drawRows();
  };
  // A movement in reps has its load or its height beside them; one in time, its load alone.
  const colsOf = (way) => (way === 's' ? ['s', ...(typed.load === 'box' ? [] : ['kg'])] : ['reps', ...(typed.load ? [typed.load === 'box' ? 'cm' : 'kg'] : [])]);
  const keepSets = () => {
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
    const lines = flow.linesOf(at());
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

  // --- The intervals of an older EMOM (#770) ----------------------------------------------------------------------

  const every = () => ({ every: $('#st-every').value, count: $('#st-count').value.trim() });
  const sayTotal = () => { $('[data-every-total]').textContent = clock(emomSeconds(every())); };
  for (const type of ['input', 'change']) section('every').addEventListener(type, sayTotal);
  $('#st-words').addEventListener('input', () => { state().parts[at().part].words = $('#st-words').value; });
  $('#st-warm')?.addEventListener('change', (event) => { state().parts[at().part].warm = event.target.checked; });

  const steps = {
    edit: { show: drawSession },
    every: {
      show: () => {
        const part = state().parts[at().part];
        $('#st-count').value = part.count;
        flow.put('st-every', part.every);
        sayTotal();
      },
      leave: () => {
        const given = every();
        if (whole(given.count, 1, Number($('#st-count').closest('[data-stepper]').dataset.max)) === null) return fail('st-count', text.textBadCount);
        Object.assign(state().parts[at().part], given);
        return true;
      },
    },
    sets: { show: openSets, leave: keepSets },
    part: {
      show: drawPart,
      leave: () => {
        const problem = problemOf(state().parts[at().part]);
        return problem === null || fail(...problem);
      },
    },
  };

  // --- Saving and leaving -----------------------------------------------------------------------------------------

  // What was changed is checked before it is sent, as « Continuer » does in a new session; the page that holds it opens.
  const partsReady = () => {
    clear(section('edit'));
    const { parts } = state();
    if (parts.length === 0) return fail('st-parts', text.textPartCount);
    if (parts.every(isRest)) return fail('st-parts', text.textOnlyRests);
    for (const [p, part] of parts.entries()) {
      const problem = reshaped(part) ? problemOf(part) : null;
      if (problem === null) continue;
      go({ step: soleStep(part) ?? 'part', part: p });
      return fail(...problem);
    }
    return true;
  };
  const ready = () => {
    if (!partsReady()) return false;
    const { parts } = state();
    if (planned || flow.ahead() || !parts.some((part) => scored(part) && (reshaped(part) || rescored(part)))) return true;
    // The fields of the scores are drawn before they are checked.
    flow.drawEnd();
    const wrong = parts.findIndex((part, p) => scored(part) && (reshaped(part) || rescored(part)) && !flow.checkScore(part, p));
    if (wrong < 0) return true;
    go({ step: 'end' });
    return flow.checkScore(parts[wrong], wrong);
  };

  $('[data-band]').hidden = false;
  for (const save of $$('[data-save-session], [data-without-rpe]')) {
    save.addEventListener('click', (event) => {
      if (save.matches('[data-without-rpe]')) {
        for (const radio of $$('input[name="Rpe"]')) radio.checked = false;
        state().rpe = null;
      }
      if (!ready()) event.preventDefault();
    });
  }
  $('[data-to-score]')?.addEventListener('click', () => {
    if (partsReady()) go({ step: 'end' });
  });
  $('[data-to-parts]')?.addEventListener('click', (event) => {
    event.preventDefault();
    go({ step: 'edit' });
  });
  $('[data-results]').addEventListener('click', (event) => {
    event.preventDefault();
    go({ step: 'end' });
  });
  $('[data-new-part]').addEventListener('click', () => go({ step: 'type', part: state().parts.length }));
  $('[data-time] a').addEventListener('click', (event) => {
    event.preventDefault();
    go({ step: 'time', part: at().part });
  });
  $('[data-new-group]').addEventListener('click', () => {
    const part = state().parts[at().part];
    let block = part.blocks.findIndex((each) => each.lines.length === 0);
    if (block < 0) block = part.blocks.push(newBlock()) - 1;
    go({ step: 'moves', part: at().part, block });
  });
  for (const leave of $$('[data-leave]')) {
    leave.addEventListener('click', (event) => {
      if (dirty() && !window.confirm(text.textLeave)) event.preventDefault();
      else flow.forget();
    });
  }
  // A menu closes when another opens, by the name they share, and when something else is touched.
  document.addEventListener('click', (event) => {
    for (const menu of $$('details.line-menu[open]')) if (!menu.contains(event.target)) menu.open = false;
  });

  return {
    // « Modifier » on a plan whose day has come opens its parts; « Valider », its date and its score.
    first: () => ({ step: validating && location.hash !== PARTS ? 'end' : 'edit' }),
    // With a date to come, « Valider » only moves the plan: its first page saves.
    followAhead: (plan) => {
      if (!validating) return;
      $('[data-next]', section('end')).textContent = plan ? text.textSave : text.textContinue;
      if (at().step === 'end') $('[data-eyebrow]', section('end')).textContent = plan ? text.textValidate : text.textValidateScore;
    },
    steps, opened, fieldsOf, dirty, place, placeOf, finish, home,
    // A part left before anything was entered in it is not kept.
    tidy: (step) => {
      const { parts } = state();
      if (step === 'edit') while (parts.length > 0 && !parts.at(-1).key && !flow.started(parts.at(-1))) parts.pop();
      if (step === 'edit') parts.forEach(dropEmpty);
      if (step === 'part') dropEmpty(parts[at().part]);
      $('[data-band] [data-leave]').hidden = step !== 'edit';
      $('[data-band]').hidden = validating && ['end', 'rpe'].includes(step);
    },
    // The page of a new part takes the place of the choice of its type, so that « OK » and the arrow come back to it.
    chosen: (part, p) => {
      replace({ step: soleStep(part) ?? 'part', part: p });
      if (!soleStep(part) && !isRenfo(part)) go({ step: 'time', part: p });
    },
    // A lift already in the part is not entered twice: sets are added to it.
    pickLift: (p, b, lift) => {
      const { blocks } = state().parts[p];
      const same = blocks.findIndex((block, i) => i !== b && block.lift?.id === lift.id);
      if (same < 0) blocks[b].lift = lift;
      go({ step: 'series', part: p, block: same < 0 ? b : same });
    },
    eyebrow: () => {
      const { step, part: p, block } = at();
      if (step === 'end') return !validating ? text.textEdit : flow.ahead() ? text.textValidate : text.textValidateScore;
      const part = state().parts[p];
      const number = format(text.textPart, p + 1);
      if (step === 'part' && part?.attempt) return [number, text.textBenchmark, typeName(part.type)].join(' · ');
      if (step === 'part' || !part) return number;
      return [number, typeName(part.type), ...(step === 'series' ? [part.blocks[block ?? 0].lift.name] : [])].join(' · ');
    },
  };
};
