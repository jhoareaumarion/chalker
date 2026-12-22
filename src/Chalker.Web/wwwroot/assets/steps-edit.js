// A saved session corrected in the steps (#767, ADR 0054, mockups modifier-mix-*). The session is in the middle: each page
// opens from it or from the page of one part, and « OK » comes back there, never to a next step. One save sends everything.
// A new session that opens already filled (#796) has the same pages, its summary in the middle, then its score and its RPE.
// steps.js, which runs after this file, holds the state and the pages it shares with a new session, and hands them over.
const correctSteps = (flow) => {
  const { form, text, $, $$, section, copy, draw, whole, clock, kgText, at, state, go, replace, depth, fail, clear, changed } = flow;
  const { sets, inBlocks, isForce, isRenfo, isRest, isText, isForTime, isEmom, inTurn, emomSeconds, warmSaid, isMax, scored, soleStep, soleRounds, titleOf, typeName, scoreOf, said, sideOf, forceLine, maxOf, loadUnit, buyInOf, linesIn, lineCount, forceSets, newBlock } = flow;
  // A plan whose day has come opens on the date and the score, then the RPE, and is done once saved (#768).
  const validating = text.edit === 'validate';
  const planned = text.edit === 'plan';
  const filled = text.edit === 'new';
  const { proposing } = flow;
  const PARTS = '#parties';

  // --- What is sent -----------------------------------------------------------------------------------------------

  const SCORE = /^(TotalReps|Outcome|RepsMissing|RepsAtCap|TimeMin|TimeSec|Rounds|ExtraReps|LastRoundState|LastRound\[\d+\])$/;
  const keyOf = (part) => ({
    shape: JSON.stringify(flow.shapeOf(part)),
    score: JSON.stringify(flow.scoreFieldsOf(part)),
    ...(filled && part.attempt && { names: linesIn(part).map((line) => line.name) }),
  });
  const reshaped = (part) => !part.key || part.key.shape !== keyOf(part).shape;
  // The score of a plan is always what the page says: what was read holds none.
  const rescored = (part) => validating || filled || !part.key || part.key.score !== keyOf(part).score;
  // A part that was not touched goes back as it was read; one whose score alone changed, with its movements as read.
  const fieldsOf = (part) => {
    if (reshaped(part)) return [...flow.shapeOf(part), ...flow.scoreFieldsOf(part)];
    return rescored(part) ? [...part.fields.filter(([name]) => !SCORE.test(name)), ...flow.scoreFieldsOf(part)] : part.fields;
  };

  const opened = () => {
    // None when the session was changed elsewhere into one the steps cannot show: what was typed is then all there is.
    const saved = flow.read(text.session) ?? flow.empty();
    for (const part of saved.parts) part.key = keyOf(part);
    if (proposing) for (const line of saved.parts.flatMap(linesIn)) line.proposed = true;
    return { ...saved, version: $('input[name="Version"]')?.value, ...(filled && { address: flow.address, asked: false }), at: { step: 'edit' } };
  };
  const digest = (given) => JSON.stringify([given.parts.map(fieldsOf), given.date, given.rpe || null, given.notes, $('#duration-typed')?.value || null]);
  const origin = digest(opened());
  const dirty = () => digest(state()) !== origin;

  // What an attempt changes of its benchmark's version, in the words of the page of a session (#797): what
  // BenchmarkPrescription.cs compares, here with the part as it was filled. One sentence per difference.
  const prescribedIn = (fields) => {
    const found = { own: {}, lines: [] };
    const more = {};
    for (const [name, value] of fields) {
      const [, list, i, key] = /^(Movements|Reps|Qty|MoreSets)\[(\d+)\](?:\.(\w+))?$/.exec(name) ?? [];
      if (!list) found.own[name] = value;
      else if (list === 'Movements') found.lines[i] = { id: value, sets: [{}] };
      else if (list === 'Reps') found.lines[i].sets[0].Reps = value;
      else if (list === 'Qty') found.lines[i].sets[0][key] = value;
      else if (key === 'Line') found.lines[value].sets.push(more[i] = {});
      else more[i][key] = value;
    }
    return found;
  };
  const quantitiesOf = (set) => new Map([[set.Unit, set.Value], [set.ExtraUnit, set.ExtraValue]].filter(([, value]) => value));
  const changesOf = (part) => {
    if (!part.attempt || !part.key?.names || !reshaped(part)) return [];
    const words = JSON.parse(text.diffs);
    const was = prescribedIn(JSON.parse(part.key.shape));
    const now = prescribedIn(flow.shapeOf(part));
    const changes = [['Duration', 'DurationMin'], ['TimeCap', 'CapMin'], ['IntervalCount', 'IntervalCount']]
      .filter(([, field]) => (was.own[field] ?? '') !== (now.own[field] ?? '')).map(([change]) => words[change]);
    for (let i = 0; i < Math.max(was.lines.length, now.lines.length); i += 1) {
      const [before, after] = [was.lines[i], now.lines[i]];
      const name = part.key.names[i];
      const say = (change, of = name) => changes.push(format(words[change], of));
      if (!before) say('Added', linesIn(part)[i].name);
      else if (!after) say('Removed');
      else {
        if (before.id !== after.id) say('Movement');
        if (before.sets.length !== after.sets.length) say('Sets');
        else if (before.sets.some((set, n) => set.Reps !== after.sets[n].Reps)) say('Reps');
        for (const [unit, value] of quantitiesOf(before.sets[0])) {
          if (after.sets.some((set) => quantitiesOf(set).get(unit) !== value)) say(unit === 'kg' ? 'Load' : 'Quantity');
        }
      }
    }
    return changes;
  };

  // --- Where the pages lead ---------------------------------------------------------------------------------------

  // « OK » and the arrow of a detail lead to the page it was opened from, however many pages were gone through.
  let touched = null;
  // A benchmark opens on its date and its score: the summary comes after the RPE (#797).
  const opens = () => state().opens ?? 'edit';
  const home = () => {
    const back = history.state?.home;
    if (at().step === 'duration') {
      replace({ step: 'end' });
      return;
    }
    if (filled && back === undefined && opens() === 'end') {
      if (at().step === 'part' && depth() > 0) history.back();
      else replace({ step: at().step === 'rpe' ? 'end' : 'edit' });
      return;
    }
    if (validating && ['end', 'rpe'].includes(at().step)) {
      if (at().step === 'rpe') replace({ step: 'end' });
      // The first page of « Valider »: the arrow leaves.
      else $('[data-band] [data-leave]').click();
      return;
    }
    if (back !== undefined && back < depth()) history.go(back - depth());
    // The first page of this visit, such as one that says what was refused.
    else if (['edit', 'part', 'end', 'rpe', 'type'].includes(at().step) || soleStep(state().parts[at().part])) replace({ step: 'edit' });
    else replace({ step: 'part', part: at().part });
  };
  const finish = () => {
    if (validating && at().step === 'end') {
      // Moved to later, the plan stays one: there is no RPE to give.
      if (!flow.ahead()) go({ step: 'rpe' });
      else if (ready()) form.requestSubmit();
      return;
    }
    // The score, then the RPE, then the summary again, which saves.
    if (filled && at().step === 'end' && !flow.ahead()) {
      go({ step: 'rpe' });
      return;
    }
    if (filled && at().step === 'rpe') state().asked = true;
    if (filled && ['end', 'rpe'].includes(at().step) && history.state?.home === undefined && opens() === 'end') {
      go({ step: 'edit' });
      return;
    }
    if (['figures', 'series', 'sets'].includes(at().step) || (at().step === 'rest' && (at().line !== undefined || at().id !== undefined))) {
      const lines = flow.linesOf(at());
      touched = lines[at().line ?? lines.length - 1];
      sets.follow(state().parts[at().part]);
    }
    home();
  };
  // A page of the history may speak of a part or a line that is gone.
  const place = (to) => {
    const part = state().parts[to?.part];
    if (to?.step === 'end') return to;
    if (to?.step === 'duration') return $('#duration-typed') ? to : { step: 'edit' };
    if (to?.step === 'rpe') return { step: (validating || filled) && !flow.ahead() ? 'rpe' : 'end' };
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
    if (to.line === undefined) return { ...to, step: to.rest ? 'rest' : part.bySets ? 'sets' : 'figures' };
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
  const wordsOf = (line, dashed, side) => {
    if (line.rests || line.rows || Number(line.series ?? 1) > 1) return unbroken([nameOf(line), said(line, false, dashed, side)].filter(Boolean).join(' – '));
    const load = line.load && line.value ? `${line.value} ${loadUnit(line.load)}${line.pair ? ' ×2' : ''}` : '';
    const first = line.max ? `${text.textMax} ${line.name}` : line.count === 'reps' ? [line.n, line.name, side].filter(Boolean).join(' ')
      : `${line.name} – ${line.count === 's' ? clock(Number(line.seconds)) : `${line.n} ${line.count}`}`;
    const held = line.count === 's' && line.kg ? `${line.kg} kg${line.kgPair ? ' ×2' : ''}` : '';
    return unbroken([first, load, held].filter(Boolean).join(' – '));
  };
  const roundsOf = (block) => {
    const rounds = whole(block.rounds, 1, 99) ?? 1;
    return format(rounds === 1 ? text.textBlockOne : text.textBlockOther, rounds);
  };
  const listOf = (title, lines, dashed, part) => {
    const list = document.createElement('ul');
    list.className = 'movement-lines';
    list.append(...lines.map((line) => {
      const item = copy('edit-line');
      draw(item, line);
      $('.line-body', item).textContent = wordsOf(line, dashed, sideOf(part, line));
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
      return blocks.flatMap((block, b) => listOf(plain ? '' : b === 0 ? roundsOf(block) : format(text.textBlockThen, roundsOf(block)), block.lines, part.attempt, part));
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
  // --- The lifts of a PR session (#821, ADR 0056) -----------------------------------------------------------------

  // The server draws the card of a lift, its chart and its target included: first as it was proposed, then for the sets as
  // they stand. A chart of other loads is never shown.
  const liftsOf = (part) => (isForce(part) ? part.blocks.filter((block) => block.lift) : []);
  // A part the athlete added, one whose lift was replaced and one of two lifts are ordinary parts.
  const proposalOf = (part) => (proposing && part.key && liftsOf(part).length === 1 ? $(`template[data-lift="${liftsOf(part)[0].lift.id}"]`) : null);
  const setsKey = (part) => JSON.stringify(flow.shapeOf(part).filter(([name]) => /^(Lifts|Sets)\[/.test(name)));
  const drawn = new Map();
  const asked = new Map();
  if (proposing) {
    for (const part of opened().parts) {
      const from = proposalOf(part);
      if (from) drawn.set(setsKey(part), from.content.firstElementChild);
    }
  }
  let leaving = false;
  window.addEventListener('pagehide', () => { leaving = true; });
  window.addEventListener('pageshow', () => { leaving = false; });
  // A question to the page about parts as they stand; nothing is saved. Null without a network.
  const ask = async (handler, about, parts) => {
    const address = new URL(location.href);
    for (const [name, value] of Object.entries({ handler, ...about })) address.searchParams.set(name, value);
    const token = $('input[name="__RequestVerificationToken"]');
    const fields = parts.flatMap((part, p) => [...flow.shapeOf(part), ...(part.drawn ?? []).map((name) => ['Drawn', name])].map(([name, value]) => [`Parts[${p}].${name}`, value]));
    const response = await fetch(address, {
      method: 'POST',
      body: new URLSearchParams([[token.name, token.value], ...fields]),
      redirect: 'manual',
      cache: 'no-store',
      signal: AbortSignal.timeout(10000),
    }).catch(() => null);
    // Not while the page is being left, which ends the request too.
    const reached = response && !UNREACHABLE.includes(response.status);
    if (!reached && !leaving) document.dispatchEvent(new Event('chalker:unreachable'));
    return reached ? response : null;
  };
  const askLift = async (part) => {
    const response = await ask('Lift', {}, [part]);
    if (!response?.ok) return null;
    return new DOMParser().parseFromString(await response.text(), 'text/html').querySelector('[data-lift-card]');
  };
  const drawLift = (card, part) => {
    const key = setsKey(part);
    const body = document.createElement('div');
    body.className = 'stack-sm';
    $('.part-tiles', card).replaceWith(body);
    if (drawn.has(key)) {
      body.replaceChildren(drawn.get(key).cloneNode(true));
      return;
    }
    const wait = copy('lift-wait');
    wait.textContent = wait.dataset.waiting;
    body.replaceChildren(...liftsOf(part).flatMap(liftOf), wait);
    if (!asked.has(key)) asked.set(key, askLift(part).catch(() => null).finally(() => asked.delete(key)));
    asked.get(key).then((answer) => {
      if (answer) {
        drawn.set(key, answer);
        body.replaceChildren(answer.cloneNode(true));
      } else wait.textContent = wait.dataset.none;
    });
  };
  if (proposing) document.addEventListener('chalker:online', () => { if (at().step === 'edit') drawFilled(); });
  // --- Another movement in a proposed Renfo (#822, ADR 0056) ------------------------------------------------------

  // The die and « Changer » are for the movements the proposal holds: the server knows their reps and their load.
  const isProposed = (part) => proposing && isRenfo(part) && Boolean(part.key) && !part.warm;
  let moving = false;
  // « nothing », « offline » or « failed », said on the page; null once the movement is changed, undefined when the page has gone on.
  const changeMove = async (p, line, movement) => {
    const part = state().parts[p];
    const was = keyOf(part).shape;
    const i = linesIn(part).indexOf(line);
    moving = true;
    const response = await ask('Move', { part: p, line: i, ...(movement && { movement }) }, state().parts);
    const answer = response?.ok ? await response.json().catch(() => null) : null;
    moving = false;
    // Changed meanwhile, the part is not the one that was asked about.
    if (state().parts[p] !== part || keyOf(part).shape !== was) return undefined;
    if (!response) return 'offline';
    if (!answer) return 'failed';
    if (!answer.part) return 'nothing';
    const [next] = flow.read(JSON.stringify({ parts: [answer.part] })).parts;
    const before = linesIn(part);
    linesIn(next).forEach((each, n) => { if (before[n]?.proposed) each.proposed = true; });
    state().parts[p] = Object.assign(next, { key: part.key, drawn: answer.drawn });
    changed();
    return null;
  };
  const sayDraw = (said) => {
    const place = $('[data-draw-said]');
    place.hidden = !said;
    place.replaceChildren(...(said ? [copy(`draw-${said}`)] : []));
  };
  const roll = async (line) => {
    if (moving) return;
    const { part: p } = at();
    const part = state().parts[p];
    clear(section('part'));
    const problem = problemOf(part);
    if (problem) {
      fail(...problem);
      return;
    }
    const i = linesIn(part).indexOf(line);
    const said = await changeMove(p, line);
    if (said === undefined || at().step !== 'part' || at().part !== p) return;
    if (said === null) drawPart();
    sayDraw(said);
    const die = $$('[data-rows] > li', section('part'))[i]?.querySelector('[data-die]');
    if (said === null) die?.classList.add('die-rolled');
    die?.focus({ preventScroll: true });
    if (said) $('[data-draw-said]').scrollIntoView({ block: 'nearest' });
  };
  // A movement chosen for a line: the choice stays open when it could not be put there.
  const pickMove = async (movement) => {
    if (moving) return;
    const { part: p, block, line: i } = at();
    const line = flow.linesOf(at())[i];
    clear(section('moves'));
    const said = await changeMove(p, line, movement);
    if (said === undefined || at().step !== 'moves' || at().part !== p) return;
    if (said) {
      fail('st-q', copy(`draw-${said}`).textContent.trim());
      return;
    }
    touched = state().parts[p].blocks[block ?? 0]?.lines[i] ?? null;
    home();
  };

  // How long the proposal is, and which of its lifts interfere, for the parts as they stand.
  const drawBasis = (parts) => {
    const lifts = parts.flatMap(liftsOf);
    const length = $('[data-length]');
    if (length) {
      const minutes = parts.reduce((sum, part) => sum + Number(part.duration), 0);
      length.hidden = lifts.length === 0 || !parts.every(isForce);
      $('strong', length).textContent = lifts.length === 1 ? format(length.dataset.one, minutes) : format(length.dataset.other, lifts.length, minutes);
    }
    const pairs = $$('[data-lift-pair]');
    for (const pair of pairs) pair.hidden = !pair.dataset.liftPair.split(' ').every((id) => lifts.some(({ lift }) => lift.id === id));
    if (pairs.length > 0) $('[data-lift-pairs]').hidden = pairs.every((pair) => pair.hidden);
  };
  const filledCard = (part, p) => {
    const { parts, asked } = state();
    const card = copy('filled-card');
    const proposal = proposalOf(part);
    const name = proposal ? format(proposal.dataset.title, part.duration) : titleOf(part);
    const link = $('a.stretched', card);
    link.textContent = name;
    link.addEventListener('click', (event) => {
      event.preventDefault();
      go({ step: soleStep(part) ?? 'part', part: p });
    });
    $('.session-head-chev strong', card).textContent = asked && !flow.ahead() && scored(part) ? scoreOf(part) : '';
    const changes = changesOf(part);
    $('[data-changes]', card).hidden = changes.length === 0;
    $('[data-changes] .muted', card).textContent = changes.join(' ');
    if (proposing && part.key && reshaped(part)) $('.part-label', card).append(' ', copy('edit-tag'));
    const menu = $('summary', card);
    menu.parentElement.name = 'parts';
    menu.parentElement.hidden = parts.length === 1;
    $('.session-head-chev', card).classList.toggle('beside-menu', parts.length > 1);
    menu.setAttribute('aria-label', format(menu.dataset.label, name));
    wireMoves(card, parts, p, (focus) => {
      drawSession();
      changed();
      ($$('[data-cards] summary')[focus] ?? $('[data-new-part]')).focus();
    });
    if (proposal) drawLift(card, part);
    else {
      // What a proposed Renfo aims for is said on its card.
      if (proposing && isRenfo(part)) $('.part-tiles', card).before(...wordsIn(part));
      flow.drawTiles(card, part);
    }
    return card;
  };
  // A session that is not saved yet: what it starts from, its date, its parts, then « Continuer » until its score was asked.
  const drawFilled = () => {
    const { parts, asked, rpe } = state();
    const plan = flow.ahead();
    const said = state().said ?? (plan && !proposing ? $('p[data-when="ahead"]', section('end')).textContent : '');
    const words = $('[data-said]');
    words.textContent = said;
    words.hidden = !said;
    const title = $('[data-results] .row-title');
    title.textContent = plan || !asked ? title.dataset.plan : parts.some(scored) ? title.dataset.all : title.dataset.noScore;
    const date = $('[data-results] [data-date]');
    date.textContent = [flow.dayOf($('#date').value), ...(asked && !plan && rpe ? [format(date.dataset.chip, rpe)] : [])].join(' · ');
    drawBasis(parts);
    $('[data-cards]').replaceChildren(...parts.map(filledCard));
    wireTileArrows($('[data-cards]'));
    $('[data-new-part]').disabled = parts.length >= Number(text.maxParts);
    $('[data-to-score]').hidden = plan || asked;
    $('[data-save-session]').hidden = !plan && !asked;
  };
  const drawSession = () => {
    clear(section('edit'));
    if (filled) {
      drawFilled();
      return;
    }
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
    sayDraw(null);
    $('h1', root).textContent = part.attempt ?? typeName(part.type);
    const hint = $('[data-attempt-hint]', root);
    if (hint) hint.hidden = !part.attempt;
    $('[data-time]', root).hidden = isRenfo(part);
    $('[data-time-said]', root).textContent = timeSaid(part);
    // A Renfo added here says how it goes, as in a new session; a saved one keeps the way it was counted (#811).
    const added = isRenfo(part) && !part.key && !part.attempt;
    flow.drawWay(root, part, 0, added);
    const full = lineCount(part) >= Number(text.maxLines) || (isForce(part) && forceSets(part) >= Number(text.maxSets));
    const groups = isForce(part) ? part.blocks.map((block, b) => ({ title: block.lift?.name ?? '', lines: block.lines, block: b, lift: block.lift }))
      : part.bySets || (part.attempt && inBlocks(part)) ? [{ title: text.textMoves, lines: part.blocks[0].lines, block: 0 }]
      : inBlocks(part) ? part.blocks.map((block, b) => ({ title: (added || isProposed(part)) && part.blocks.length === 1 ? '' : format(text.textBlock, b + 1), lines: block.lines, block: b, rounds: block }))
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
        const row = copy(isProposed(part) ? 'draw-row' : 'edit-row');
        const name = isForce(part) ? forceLine(line) : nameOf(line);
        if (isForce(part)) $('svg', $('[data-open-line]', row)).remove();
        else draw($('[data-open-line]', row), line);
        $('.row-title', row).textContent = name;
        $('.mv-sum', row).textContent = isForce(part) ? format(text.textKg, line.load) : unbroken(said(line, false, part.attempt, sideOf(part, line)));
        $('[data-open-line]', row).addEventListener('click', (event) => {
          event.preventDefault();
          go({ ...there, step: isForce(part) ? 'series' : 'figures', line: i });
        });
        for (const button of $$('[data-label]', row)) {
          const words = format(button.dataset.label, name);
          button.setAttribute('aria-label', words);
          button.title = words;
        }
        if (isProposed(part)) {
          $('summary', row).parentElement.name = 'lines';
          const die = $('[data-die]', row);
          if (line.proposed && !line.rests) {
            die.addEventListener('click', () => roll(line));
            const change = copy('draw-change');
            change.addEventListener('click', () => {
              clear(root);
              const problem = problemOf(part);
              if (problem) fail(...problem);
              else go({ ...there, step: 'moves', line: i });
            });
            $('.line-menu-pop', row).prepend(change);
          } else {
            die.remove();
            row.classList.remove('has-die');
          }
        }
        wireMoves(row, lines, i, (focus) => {
          const b = $$('[data-groups-of] > section', root).indexOf(group);
          sets.follow(part);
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

  if (!filled) $('[data-band]').hidden = false;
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
  // #906: the duration of the session on a page of its own, the wheel. Saved there, it is typed: the minutes go in a field
  // posted with the form, and nothing changes unless it is saved.
  const typed = $('#duration-typed');
  if (typed) {
    form.addEventListener('click', (event) => {
      if (event.target.closest('[data-do="duration"]')) {
        fillField('edit-duration-field', typed.value || $('[data-duration-card]').dataset.minutes || 60);
        go({ step: 'duration' });
      } else if (event.target.closest('[data-duration-save]')) {
        typed.value = $('#edit-duration-field').value;
        const card = $('[data-duration-card]');
        $('[data-duration-line]', card).hidden = false;
        $('[data-duration-none]', card).hidden = true;
        $('[data-duration-minutes]', card).textContent = typed.value;
        const source = $('[data-duration-source]', card);
        source.textContent = source.dataset.typed;
        const change = $('[data-duration-change]', card);
        change.textContent = change.dataset.change;
        changed();
        if (depth() > 0) history.back();
        else replace({ step: 'end' });
      }
    });
  }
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
    first: () => ({ step: validating && location.hash !== PARTS ? 'end' : opens() }),
    // With a date to come, « Valider » only moves the plan: its first page saves.
    followAhead: (plan) => {
      if (filled) $('[data-next]', section('end')).textContent = plan && opens() === 'edit' ? text.textOk : text.textContinue;
      if (!validating) return;
      $('[data-next]', section('end')).textContent = plan ? text.textSave : text.textContinue;
      if (at().step === 'end') $('[data-eyebrow]', section('end')).textContent = plan ? text.textValidate : text.textValidateScore;
    },
    // The arrow of the page a new session opened on leaves by its link.
    leaves: () => filled && ['edit', opens()].includes(at().step),
    redraw: drawPart,
    steps, opened, fieldsOf, dirty, place, placeOf, finish, home, pickMove,
    // The choice of movements is open for a line that has one already.
    changing: () => proposing && at().step === 'moves' && at().line !== undefined,
    // A part left before anything was entered in it is not kept.
    tidy: (step) => {
      const { parts } = state();
      if (step === 'edit') while (parts.length > 0 && !parts.at(-1).key && !flow.started(parts.at(-1))) parts.pop();
      if (step === 'edit') parts.forEach(dropEmpty);
      if (step === 'part') dropEmpty(parts[at().part]);
      // What was chosen is above the date, where a benchmark opens.
      if (filled && step === 'end') {
        const wod = $('[data-wod]');
        wod.hidden = opens() !== 'end';
        wod.replaceChildren(...(wod.hidden ? [] : parts.map(filledCard)));
        for (const menu of $$('details', wod)) menu.remove();
        wireTileArrows(wod);
      }
      if (filled) return;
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
      if (filled && (['edit', 'end'].includes(step) || (step === 'part' && state().parts[p]?.attempt))) return state().eyebrow ?? state().title;
      if (step === 'end' || step === 'duration') return !validating ? text.textEdit : flow.ahead() ? text.textValidate : text.textValidateScore;
      const part = state().parts[p];
      const number = format(text.textPart, p + 1);
      if (step === 'part' && part?.attempt) return [number, text.textBenchmark, typeName(part.type)].join(' · ');
      if (step === 'part' || !part) return number;
      return [number, typeName(part.type), ...(step === 'series' ? [part.blocks[block ?? 0].lift.name] : [])].join(' · ');
    },
  };
};
