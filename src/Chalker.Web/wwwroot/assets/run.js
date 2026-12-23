// The run of a planned session (ADR 0032): one step at a time, from the steps the server rendered. Progress is kept on
// the phone and nothing is sent here. The script holds no text: the page sends it written.
(() => {
  // Loaded on every page, it concerns two: the run and the profile.
  const root = document.getElementById('run');
  const hear = document.querySelector('[data-hear]');
  if (!root && !hear) return;

  // The beeps of a gym timer (#267). Browsers only let sound start after a touch, so the context is opened on the first.
  let audio;
  const unlock = () => {
    if (!window.AudioContext) return;
    audio ??= new AudioContext();
    if (audio.state === 'suspended') audio.resume();
  };
  document.addEventListener('pointerdown', unlock);
  document.addEventListener('keydown', unlock);
  function tone(frequency, duration, delay = 0) {
    if (!audio) return;
    const start = audio.currentTime + delay;
    const oscillator = audio.createOscillator(), gain = audio.createGain();
    // A triangle wave is softer on the ear than a square one, so it plays louder.
    oscillator.type = 'triangle';
    oscillator.frequency.value = frequency;
    gain.gain.setValueAtTime(0, start);
    gain.gain.linearRampToValueAtTime(0.5, start + 0.01);
    gain.gain.setValueAtTime(0.5, start + duration - 0.02);
    gain.gain.linearRampToValueAtTime(0, start + duration);
    oscillator.connect(gain).connect(audio.destination);
    oscillator.start(start);
    oscillator.stop(start + duration);
  }
  const beeps = {
    // Ten seconds left.
    warn() { tone(660, 0.12); tone(660, 0.12, 0.2); },
    // Each second of the countdown.
    count() { tone(440, 0.15); },
    // What comes next starts.
    go() { tone(880, 0.7); },
  };

  // The profile: hear the sequence with the countdown chosen.
  if (hear) {
    hear.hidden = false;
    hear.addEventListener('click', () => {
      unlock();
      const seconds = Number(document.querySelector('input[name=Countdown]:checked').value);
      beeps.warn();
      for (let i = 1; i <= seconds; i += 1) setTimeout(beeps.count, 1000 * i);
      setTimeout(beeps.go, 1000 * (seconds + 1));
    });
  }

  if (!root) return;
  const L = root.dataset;
  const $ = (id) => document.getElementById(id);
  const number = (value) => (value === undefined || value === '' ? null : Number(value));
  const PARTS = [...document.querySelectorAll('[data-part][data-title]')].map((part) => ({
    short: part.dataset.short,
    title: part.dataset.title,
    // The tiles of what the part needs, written by the page for every bar (#715).
    gear: part.querySelector('[data-part-tiles]'),
    // A part that searches for a first max (#571): the run asks the reps left after each set of 3.
    search: part.querySelector('[data-search]:not([data-search=""])') !== null,
    // A WOD (ADR 0049): one step, its lines shown on it, its score asked at the end; the tiles of its round for the recap.
    wod: part.dataset.wod || null,
    lines: part.querySelector('[data-wod-lines]'),
    // What an adjustment before the run changed in the part (#909), shown under its row at the start.
    changes: part.querySelector('template[data-changes]'),
    tiles: [...part.querySelectorAll('[data-wod-tiles] li')].map((item) => ({ name: item.dataset.name, scheme: item.textContent })),
    steps: [...part.querySelectorAll('[data-step]')].map((step) => {
      const d = step.dataset;
      return { kind: d.kind, name: d.name, detail: d.detail, reps: number(d.reps), load: number(d.load), loadable: d.loadable === 'true', pair: d.pair === 'true', barbell: d.barbell === 'true', between: d.between === 'true', betweenSets: d.betweenSets === 'true',
        // A set of a Force part can fail; one of a PR attempt gets the advice of what to do next (#570).
        force: d.force === 'true', warmup: d.warmup === 'true', attempt: d.attempt === 'true',
        search: d.search ? d.search.split(',').map(Number) : null, seconds: number(d.seconds), max: number(d.max), cost: Number(d.cost), round: Number(d.round), rounds: number(d.rounds), skillset: d.skillset,
        // The ladder of scaling of a set of a Renfo, easiest first, the place of the planned movement on it and the rungs done on a box (#305).
        ladder: d.ladder ? d.ladder.split('|') : null, side: d.side || null, ladderSides: d.ladderSides ? d.ladderSides.split(',') : [], rung: number(d.rung), boxes: d.ladderBox ? d.ladderBox.split(',').map(Number) : [] };
    }),
  }));

  // The steps as the page wrote them: the run adds some after a failed attempt (#570).
  // The figure of each movement a run can show, its ladders included: the symbols are in the page, so that the recap
  // draws them offline.
  const FIGURES = JSON.parse(L.figures || '{}');
  const BASE = PARTS.map((part) => part.steps.slice());

  // What to put on each bar for each load it can take (#333), written by the page: what it says (t) and the plates of
  // one side (p), when there are some. The bar is the profile's until another is chosen for this run (#340), kept with
  // its progress.
  const PLATES = JSON.parse(L.plates || '{}');
  const bar = () => state.bar ?? Number(L.barKg);
  const plates = (load) => PLATES[bar()]?.[load]?.t ?? (load < bar() ? L.lPlatesBelow : L.lPlatesInexact);

  const KEY = `chalker-run:${L.key}`;
  // failed: the steps said failed; advice: a failed attempt waits for what to do next; added: the sets added after a failed
// attempt (#570); asking: a set of the first-PR search is done and its reps in reserve are asked, rir: the answers (#571); cut: the step the part ends at when its lift was ended early.
// scores: what the score screen holds, by the name of each field (ADR 0049).
const fresh = () => ({ part: 0, screen: 'start', started: null, scores: {}, parts: PARTS.map(() => ({ step: 0, left: null, endsAt: null, paused: false, skipped: {}, reps: {}, loads: {}, held: {}, failed: {}, advice: false, asking: false, rir: {}, added: [], cut: null, variants: {} })) });
  let state = fresh();
  try {
    const kept = JSON.parse(localStorage.getItem(KEY));
    if (kept?.parts.length === PARTS.length) state = kept;
  } catch { /* nothing kept, or unreadable: start again */ }
  state.scores ??= {};
  // The sets added during the run come back before anything reads the steps.
  state.parts.forEach((part, i) => {
    Object.assign(part, { failed: part.failed ?? {}, advice: part.advice ?? false, asking: part.asking ?? false, rir: part.rir ?? {}, added: part.added ?? [], cut: part.cut ?? null, variants: part.variants ?? {} });
    part.added.forEach(({ index, steps }) => PARTS[i].steps.splice(index + 1, 0, ...steps));
  });
  // A refused validation says why on the first screen. A done part has no screen of its own.
  if (L.lProblem || (state.screen === 'step' && state.parts[state.part].step >= (state.parts[state.part].cut ?? PARTS[state.part].steps.length))) state.screen = 'start';
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* the run goes on, unsaved */ } };

  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const decimal = (value) => String(value).replace('.', ',');
  const at = (i = state.part) => state.parts[i];
  const stepOf = (i = state.part) => PARTS[i].steps[at(i).step];
  // A lift ended early leaves the sets after it unreached (#570).
  const end = (i) => at(i).cut ?? PARTS[i].steps.length;
  const done = (i) => at(i).step >= end(i);
  const skips = (i) => Object.keys(at(i).skipped).length;
  // What was done: the plan's reps and load until corrected with − and +.
  const repsOf = (index, i = state.part) => at(i).reps?.[index] ?? PARTS[i].steps[index].reps;
  // A changed load holds for the later sets of the same movement.
  function loadOf(index, i = state.part) {
    const steps = PARTS[i].steps;
    // A set added after a failure has its own load, and gives none to the sets planned after it.
    if (steps[index].extra && at(i).loads?.[index] === undefined) return steps[index].load;
    for (let j = index; j >= 0; j -= 1) {
      if (steps[j].extra && j !== index) continue;
      if (steps[j].name === steps[index].name && at(i).loads?.[j] !== undefined) return at(i).loads[j];
    }
    return steps[index].load;
  }
  // The load − and + start from when none is planned: the empty bar for a hold of the barbell (#714).
  const firstLoad = (index) => (stepOf().max && PARTS[state.part].steps[index].barbell ? bar() : 12.5);
  // The rung of the ladder a set is done at, when the athlete moved off the planned movement (#305).
  const scaled = (index, i = state.part) => at(i).variants[index] !== undefined;
  const rungOf = (index, i = state.part) => at(i).variants[index] ?? PARTS[i].steps[index].rung;
  const nameOf = (index, i = state.part) => (scaled(index, i) ? PARTS[i].steps[index].ladder[rungOf(index, i)] : PARTS[i].steps[index].name);
  // A variant keeps the reps, has no load, and a box one takes the default box height.
  const boxOf = (index, i = state.part) => (scaled(index, i) && PARTS[i].steps[index].boxes.includes(rungOf(index, i)) ? Number(L.boxCm) : null);
  const changed = (i) => skips(i) > 0 || Object.keys(at(i).variants).length > 0 || at(i).added.length > 0 || Object.keys(at(i).failed).length > 0 || Object.keys(at(i).rir).length > 0 || PARTS[i].steps.some((step, index) => step.kind !== 'rest'
    && (repsOf(index, i) !== step.reps || (step.load !== null && loadOf(index, i) !== step.load)));
  // #995: « arm » or « leg » when the reps are those of each side, said by the movement shown, a variant included.
  const sideOf = (index, i = state.part) => (scaled(index, i) ? PARTS[i].steps[index].ladderSides[rungOf(index, i)] || null : PARTS[i].steps[index].side);
  const repsWord = (side) => (side === 'arm' ? L.lRepsArm : side === 'leg' ? L.lRepsLeg : L.lReps);
  const target = (step, reps = step.reps, load = step.load) => [reps && `${reps} ${repsWord(step.side)}`, load !== null && `${step.pair ? '2 × ' : ''}${decimal(load)} kg`,
    step.seconds && clock(step.seconds), step.kind !== 'free' && step.detail].filter(Boolean).join(' · ');
  const planned = (index, i = state.part) => target(PARTS[i].steps[index], repsOf(index, i), loadOf(index, i));
  // What a set was done with: the planned movement as planned, a variant by its reps and its box.
  const result = (index, i = state.part) => (scaled(index, i)
    ? [`${repsOf(index, i)} ${repsWord(sideOf(index, i))}`, boxOf(index, i) !== null && `${decimal(boxOf(index, i))} cm`].filter(Boolean).join(' · ') : planned(index, i));

  // Time is read from the clock, not counted, so a locked screen loses nothing.
  const left = () => (at().paused || !at().endsAt ? at().left : Math.max(0, Math.ceil((at().endsAt - Date.now()) / 1000)));
  const run = (seconds) => Object.assign(at(), { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  const pause = () => { if (at().endsAt) Object.assign(at(), { left: left(), endsAt: null, paused: true }); };
  const clear = () => Object.assign(at(), { left: null, endsAt: null, paused: false, prep: false });
  // The get-ready countdown before an effort the athlete starts.
  const countdown = Number(L.countdown);
  const prepare = () => { at().prep = true; run(countdown); };
  // A loaded hold is timed for up to its longest target: how long it was held is what judges its load (#358).
  const effort = () => { at().prep = false; run(stepOf().max ?? stepOf().seconds); };
  // A rest starts by itself; an effort waits for the athlete.
  const enter = () => {
    clear();
    // Nothing to set up when no part follows, the later ones having been done first.
    if (!done(state.part) && stepOf().between && nextPart() < 0) at().step += 1;
    if (!done(state.part) && stepOf().kind === 'rest' && stepOf().seconds) run(stepOf().seconds);
  };
  // The last step before this one that is not a rest.
  const workBefore = (i, end) => {
    for (let j = end - 1; j >= 0; j -= 1) if (PARTS[i].steps[j].kind !== 'rest') return j;
    return null;
  };
  // A done part opened to correct it, then left as it was, stays done.
  const close = () => {
    if (!at().reopened) return;
    clear();
    Object.assign(at(), { step: end(state.part), reopened: false });
  };
  // Opening a done part goes back to its last set.
  const go = (i) => {
    close();
    pause();
    state.part = i;
    state.screen = 'step';
    if (done(i)) { clear(); Object.assign(at(), { step: workBefore(i, at().step), reopened: true }); }
  };
  const nextPart = () => PARTS.findIndex((_, i) => i > state.part && !done(i));
  // The WODs done, whose score is asked before the recap (ADR 0049).
  const scoring = () => PARTS.map((_, i) => i).filter((i) => PARTS[i].wod && done(i) && !at(i).skipped[0]);
  const ending = () => { state.screen = scoring().length ? 'score' : 'end'; };
  // The last set of a part leads to the next one, and the last part to the scores, then the recap.
  const leaveWhenDone = () => {
    if (!done(state.part)) return;
    const next = nextPart();
    if (next < 0) ending();
    else go(next);
  };
  const advance = (skipped = false) => {
    const step = stepOf();
    if (skipped) at().skipped[at().step] = true;
    else delete at().skipped[at().step];
    if (!skipped && step.max && at().left !== null && !at().prep) (at().held ??= {})[at().step] = Math.max(0, step.max - left());
    at().step += 1;
    at().reopened = false;
    enter();
    leaveWhenDone();
  };

  // Sets added after a failed attempt (#570), after the step at `index`: what was kept by step number moves with the
  // steps after them, and taking them back (undo) moves it again.
  const KEPT = ['skipped', 'reps', 'loads', 'held', 'failed', 'rir'];
  const moved = (map, index, count) => Object.fromEntries(Object.entries(map).map(([key, value]) => [Number(key) > index ? Number(key) + count : key, value]));
  function insert(index, steps, ends) {
    PARTS[state.part].steps.splice(index + 1, 0, ...steps);
    for (const key of KEPT) at()[key] = moved(at()[key], index, steps.length);
    at().added.push({ index, steps, ends });
    if (ends) at().cut = index + 1 + steps.length;
  }
  function takeBack({ index, steps, ends }) {
    PARTS[state.part].steps.splice(index + 1, steps.length);
    for (const key of KEPT) {
      for (let n = index + 1; n <= index + steps.length; n += 1) delete at()[key][n];
      at()[key] = moved(at()[key], index, -steps.length);
    }
    at().added = at().added.filter((added) => added.index !== index);
    if (ends) at().cut = null;
  }
  // The rest before a retry or a lower load, and the set itself, as the steps of the part.
  const rest = (seconds) => ({ kind: 'rest', name: L.lRestName, reps: null, load: null, loadable: false, between: false, seconds, cost: seconds, round: 1, extra: true });
  // The next set of the first-PR search: a set of 3 with the load the reps in reserve gave (#571).
  const searched = (from, load, more) => ({ ...from, load, extra: true, more });
  const attempt = (from, load, how) => ({ ...from, kind: 'set', load, reps: repsOf(at().step), seconds: null, max: null, extra: true, [how]: true, retry: how === 'retry', lowered: how === 'lowered' });
  // The loads to lower a failed attempt to: 2,5 % then 5 % less, to 2,5 kg, never under the bar.
  const lowerings = (load) => [[0.975, '2,5'], [0.95, '5']]
    .map(([factor, percent]) => ({ load: Math.max(bar(), Math.round((load * factor) / 2.5) * 2.5), percent }))
    .filter((option, n, all) => option.load < load && all.findIndex((other) => other.load === option.load) === n);

  function scale(by) {
    const step = stepOf(), rung = rungOf(at().step) + by;
    if (!step.ladder?.[rung]) return;
    if (rung === step.rung) delete at().variants[at().step]; else at().variants[at().step] = rung;
  }

  const actions = {
    // Opens the choice of the bar in its tile, or closes it.
    bar() {
      const choice = $('run-bars');
      choice.hidden = !choice.hidden;
      root.querySelector('[data-do=bar]').setAttribute('aria-expanded', String(!choice.hidden));
      if (!choice.hidden) choice.querySelector(':checked').focus();
    },
    begin() {
      state.started ??= Date.now();
      const i = PARTS.findIndex((_, n) => !done(n));
      if (i < 0) ending(); else go(i);
    },
    // Every score is there and valid, or the athlete is kept on the screen with what to correct (ADR 0049).
    scored() {
      scoreErrors = checkScores();
      if (scoreErrors.length === 0) state.screen = 'end';
    },
    score() { state.screen = 'score'; },
    // #906: the duration of the session corrected on a screen of its own; saved there it is typed, and nothing changes
    // unless it is saved. It comes back to the summary, whose choices are kept.
    duration() {
      fillField('run-duration-field', state.typed ?? runMinutes() ?? 60);
      state.screen = 'duration';
    },
    durationSave() {
      state.typed = Number($('run-duration-field').value) || null;
      state.screen = 'end';
    },
    durationBack() { state.screen = 'end'; },
    open(i) { state.started ??= Date.now(); go(i); },
    home() { close(); pause(); state.screen = 'start'; },
    // With no timer running, during a set, pausing only marks the athlete as away.
    pause() {
      if (!at().paused) { if (at().endsAt) pause(); else at().paused = true; }
      else if (at().left !== null) run(at().left);
      else at().paused = false;
    },
    more() { const seconds = left() + 15; if (at().paused) at().left = seconds; else run(seconds); },
    // Back to the last set done or skipped, over the rest, to do it again.
    undo() {
      // A failed attempt waiting for its advice is taken back to the set.
      if (at().advice) { delete at().failed[at().step]; at().advice = false; return; }
      // A search set done and waiting for its reps in reserve is taken back to the set.
      if (at().asking) { at().asking = false; return; }
      const previous = workBefore(state.part, at().step);
      if (previous === null) return;
      clear();
      delete at().skipped[previous];
      delete at().failed[previous];
      delete at().rir[previous];
      at().added.filter((added) => added.index === previous).forEach(takeBack);
      Object.assign(at(), { step: previous, reopened: false });
    },
    skip() { advance(true); },
    // A Force set failed (#570): a warm-up or an ordinary set is only noted; an attempt of a PR session asks what to do.
    fail() {
      at().failed[at().step] = true;
      at().paused = false;
      // A failed set ends the first-PR search (#571).
      if (stepOf().search) { insert(at().step, [], true); advance(); }
      else if (stepOf().attempt) at().advice = true; else advance();
    },
    // The same load once more after a rest; the attempts planned after it are kept.
    retry() {
      const index = at().step, load = loadOf(index);
      insert(index, [rest(Number(L.retryRest)), attempt(stepOf(), load, 'retry')], false);
      at().advice = false;
      advance();
    },
    // A lighter load ends the lift with that set.
    lower(part, load) {
      insert(at().step, [rest(Number(L.retryRest)), attempt(stepOf(), load, 'lowered')], true);
      at().advice = false;
      advance();
    },
    // The lift ends with the failed set.
    end() {
      const index = at().step;
      at().added.push({ index, steps: [], ends: true });
      at().cut = index + 1;
      at().advice = false;
      advance();
    },
    // The reps left after a set of the search (#571): 0 or 1 ends it, else the next set of 3 comes after its rest, with the
    // load the page gave for that answer. The search stops too when the bar could not hold more.
    reserve(part, answer) {
      const index = at().step, more = stepOf().search[answer], load = loadOf(index) + more;
      at().added.filter((added) => added.index === index).forEach(takeBack);
      at().rir[index] = answer;
      at().asking = false;
      if (more === 0 || load > Number(L.maxLoad)) insert(index, [], true);
      else insert(index, [rest(Number(L.searchRests.split(',')[answer])), searched(stepOf(), load, more)], false);
      advance();
    },
    // The athlete stops the search where it is: the set not done yet is left, and what was found is kept (#571).
    stop() {
      const index = at().step;
      at().added.push({ index: workBefore(state.part, index) ?? -1, steps: [], ends: true });
      at().cut = index;
      at().paused = false;
      clear();
      at().reopened = false;
      leaveWhenDone();
    },
    // One rung along the ladder, back on the planned one when it is reached again (#305).
    easier() { scale(-1); },
    harder() { scale(1); },
    back() { delete at().variants[at().step]; },
    less(part, index) { (at().reps ??= {})[index] = Math.max(0, repsOf(index) - 1); },
    plus(part, index) { (at().reps ??= {})[index] = repsOf(index) + 1; },
    // The first press on a load the plan did not give proposes 12,5 kg.
    lighter(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? firstLoad(index) : Math.max(0, loadOf(index) - 2.5); },
    heavier(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? firstLoad(index) : loadOf(index) + 2.5; },
    main() {
      const step = stepOf();
      if (step.kind === 'rest') {
        // Passing a rest jumps to its countdown; pressed again, to its end.
        if (step.seconds && left() > countdown) run(countdown);
        else finish();
      } else if (at().prep) { beeps.go(); effort(); }
      else if (step.kind === 'timed' && at().left === null) prepare();
      else if (step.search) { at().paused = false; at().asking = true; }
      else { at().paused = false; advance(); }
    },
  };

  const status = (i) => `${done(i) ? L.lDone : at(i).step ? L.lStarted : L.lTodo}${changed(i) ? ` · ${L.lChanged}` : ''}`;
  const element = (tag, properties) => Object.assign(document.createElement(tag), properties);
  const partButton = (i, className) => {
    const button = element('button', { type: 'button', className });
    Object.assign(button.dataset, { do: 'open', part: i });
    return button;
  };

  function list(node, details = () => [], className = '') {
    node.replaceChildren(...PARTS.map((part, i) => {
      const item = element('li', { className });
      const button = partButton(i, 'btn run-part-row');
      button.append(element('strong', { textContent: part.title }), element('span', { textContent: status(i) }));
      item.append(button, ...details(i).map((text) => {
        if (text instanceof Node) return text;
        if (typeof text === 'string') return element('p', { className: 'muted', textContent: text });
        const line = element('p', {});
        line.append(element('strong', { className: 'num', textContent: text.strong }));
        return line;
      }));
      return item;
    }));
  }

  // The recap as the tiles of a session (#717). A weight, a length, and « 75 à 80 » for what differs.
  const kg = (value) => `${decimal(value)}\u00a0kg`;
  const length = (seconds) => {
    const minutes = Math.floor(seconds / 60), rest = seconds % 60;
    return (minutes ? (rest ? L.lMinSec.replace('{0}', minutes).replace('{1}', rest) : L.lMin.replace('{0}', minutes)) : L.lSec.replace('{0}', rest)).replaceAll(' ', '\u00a0');
  };
  const spread = (values, show = decimal) => {
    const low = Math.min(...values), high = Math.max(...values);
    return low === high ? show(low) : L.lRange.replace('{0}', show(low)).replace('{1}', show(high));
  };

  // What a set was done with, as the recap needs it.
  function doneSet(i, index) {
    const step = PARTS[i].steps[index], variant = scaled(index, i);
    const reps = repsOf(index, i), load = variant ? null : loadOf(index, i);
    return { name: nameOf(index, i), reps, load, box: boxOf(index, i), failed: Boolean(at(i).failed[index]), reserve: at(i).rir[index], side: sideOf(index, i),
      // A loaded hold is told by the seconds held (#358).
      seconds: step.max ? Math.round(at(i).held?.[index] ?? step.seconds) : step.seconds,
      adjusted: reps !== step.reps || (!variant && step.load !== null && load !== step.load) };
  }

  // « 4 × 12 · 45 kg », « 3-3-3-2 · 85 kg », « 5 × 50 kg » for one set of 5, « 3 × 45 s · 40 kg » for a hold.
  function scheme(sets, step) {
    const [first] = sets, count = sets.length, same = (key) => new Set(sets.map((set) => set[key])).size === 1;
    const loads = sets.map((set) => set.load).filter((load) => load !== null);
    const load = loads.length ? `${step.pair ? '2 × ' : ''}${spread(loads)}\u00a0kg` : null;
    if (first.reps !== null) {
      const reps = sets.map((set) => set.reps);
      const many = same('reps') ? `${count} × ${first.reps}` : count <= 6 ? reps.join('-') : `${count} × ${spread(reps)}`;
      const seconds = first.seconds ? length(first.seconds) : null;
      // #995: the side, then the load, on lines of their own.
      if (first.side) return [[count === 1 ? String(first.reps) : many, seconds].filter(Boolean).join(' · '), L[first.side === 'arm' ? 'lSideArm' : 'lSideLeg'], load].filter(Boolean).join('\n');
      return count === 1 && load && !seconds ? `${first.reps} × ${load}` : [count === 1 ? String(first.reps) : many, seconds, first.box !== null && `${decimal(first.box)} cm`, load].filter(Boolean).join(' · ');
    }
    // A hold or a distance has no reps: its length or its quantity, once a set.
    const each = first.seconds ? spread(sets.map((set) => set.seconds), length) : step.kind === 'free' ? '' : step.detail;
    return [each && (count === 1 ? each : `${count} × ${each}`), load].filter(Boolean).join(' · ') || L.lDoneOne;
  }

  // The movements of a part as tiles: the sets of a movement together (the warm-up apart), each attempt of a PR session
  // alone; what was skipped or not reached counted per movement, on its last tile.
  function movementTiles(i) {
    const records = [], byKey = new Map();
    PARTS[i].steps.forEach((step, index) => {
      // The sets after a lift ended early are neither done nor missing.
      if (step.kind === 'rest' || index >= end(i)) return;
      const own = Boolean(step.attempt || (PARTS[i].search && !step.warmup)), key = `${step.name}|${step.warmup}`;
      let record = own ? null : byKey.get(key);
      if (!record) {
        record = { step, own, sets: [], skipped: 0, missing: 0 };
        records.push(record);
        if (!own) byKey.set(key, record);
      }
      if (index >= at(i).step) record.missing += 1;
      else if (at(i).skipped[index]) record.skipped += 1;
      else record.sets.push(doneSet(i, index));
    });
    const count = (n, one, other) => (n === 1 ? L[one] : L[other].replace('{0}', n));
    return records.flatMap(({ step, own, sets, skipped, missing }) => {
      const groups = [];
      for (const set of sets) {
        const last = groups.at(-1);
        if (last && !own && last[0].name === set.name && !last[0].failed && !set.failed) last.push(set);
        else groups.push([set]);
      }
      const tiles = groups.map((group) => {
        const [first] = group;
        // A failed set says what was tried, as the alert above does.
        const tags = [step.warmup && { text: L.lWarmupTag }, group.some((set) => set.adjusted) && { text: L.lAdjusted, className: 'tag tag-modified' },
          first.failed && { text: L.lFailed, className: 'tag tag-error' }, first.reserve !== undefined && { text: L.lReserve.replace('{0}', first.reserve === 5 ? '5+' : first.reserve) }];
        return { name: first.name, scheme: scheme(group, step), instead: first.name !== step.name ? step.name : null, tags };
      });
      // A movement with no set done has its name and « – ».
      if (!tiles.length) tiles.push({ name: step.name, scheme: '–', instead: null, tags: [step.warmup && { text: L.lWarmupTag }] });
      tiles.at(-1).tags.push(skipped && { text: count(skipped, 'lSkippedOne', 'lSkippedOther') }, missing && { text: count(missing, 'lMissingSetsOne', 'lMissingSetsOther') });
      return tiles.map((tile) => ({ ...tile, tags: tile.tags.filter(Boolean) }));
    });
  }

  // The lines of a scheme are apart (#995).
  function schemeOf(written) {
    const node = element('span', { className: 'tile-scheme num' });
    node.append(...written.split('\n').flatMap((line, i) => (i ? [element('br', {}), line] : [line])));
    return node;
  }

  function movementTile({ name, scheme: written, instead, tags }) {
    const item = element('li', { className: 'tile' });
    const figure = shape('svg', { class: 'lift-picto', viewBox: '0 0 48 48', 'aria-hidden': 'true', focusable: 'false' });
    figure.append(shape('use', { href: `#fig-${FIGURES[name] ?? 'neutral'}` }));
    item.append(figure, element('span', { className: 'tile-name', textContent: name }), schemeOf(written),
      ...(instead ? [element('span', { className: 'small muted', textContent: L.lInstead.replace('{0}', instead) })] : []),
      ...tags.map(({ text, className = 'tag' }) => element('span', { className, textContent: text })));
    return item;
  }

  // The row of a session card, with its arrows when it does not fit (#450); wired once the recap is on the page.
  function tilesRow(title, tiles) {
    const nav = element('div', { className: 'tiles-nav' });
    nav.dataset.tileNav = 'fit';
    const sprite = $('run-pause').querySelector('use').getAttribute('href');
    const arrow = (step, symbol, label) => {
      const button = element('button', { type: 'button', className: 'picker-arrow', hidden: true });
      button.dataset.step = step;
      button.setAttribute('aria-label', `${label}, ${title}`);
      const icon = shape('svg', { class: 'icon', 'aria-hidden': 'true', focusable: 'false' });
      icon.append(shape('use', { href: sprite.replace(/#.*/, `#${symbol}`) }));
      button.append(icon);
      return button;
    };
    const row = element('ul', { className: 'tiles' });
    row.append(...tiles.map(movementTile));
    nav.append(arrow(-1, 'i-back', L.lPrevious), row, arrow(1, 'i-chevron', L.lNextTile));
    return nav;
  }

  // What was done in a part: a WOD's score, then the tiles of its round; else the tiles of its movements.
  function recap(i) {
    const part = PARTS[i];
    const score = part.wod ? scoreText(i) : null;
    // A WOD passed or not reached is said on each tile, as for a movement.
    const wod = part.tiles.map((tile) => ({ ...tile, instead: null, tags: at(i).skipped[0] ? [{ text: L.lSkippedOne }] : done(i) ? [] : [{ text: L.lMissingSetsOne }] }));
    const tiles = part.wod ? wod : movementTiles(i);
    return [...(score ? [{ strong: score }] : []), ...(tiles.length ? [tilesRow(part.title, tiles)] : [])];
  }

  // The sets said failed, all parts together, above the recap (#570).
  function renderFailed() {
    const failed = PARTS.flatMap((part, i) => part.steps.map((step, index) => ({ part, step, index, i }))
      .filter(({ index, i }) => at(i).failed[index] && index < at(i).step));
    $('run-failed').hidden = failed.length === 0;
    $('run-failed-list').replaceChildren(...failed.map(({ part, step, index, i }) => element('li', { textContent: `${part.title} · ${step.name} : ${planned(index, i)}` })));
  }

  // What each first-PR search found: its heaviest completed set of 3, which becomes a record when the session is saved (#571).
  function renderFound() {
    const lines = PARTS.flatMap((part, i) => {
      if (!part.search) return [];
      const loads = part.steps.map((step, index) => ({ step, index })).filter(({ step, index }) => step.search && index < at(i).step && !at(i).skipped[index]
        && !at(i).failed[index] && repsOf(index, i) === 3).map(({ index }) => loadOf(index, i));
      const name = part.steps.find((step) => step.search).name;
      return [{ text: `${name} · ${loads.length ? L.lFound.replace('{0}', decimal(Math.max(...loads))) : L.lFoundNone}`, found: loads.length > 0 }];
    });
    $('run-found').hidden = lines.length === 0;
    $('run-found-list').replaceChildren(...lines.map(({ text }) => element('li', { textContent: text })));
    $('run-found-text').textContent = L.lFoundText;
    $('run-found-text').hidden = !lines.some(({ found }) => found);
  }

  function renderParts() {
    const next = PARTS.findIndex((_, i) => i > state.part && !done(i));
    $('run-parts').replaceChildren(...PARTS.map((part, i) => {
      const current = i === state.part;
      const kind = current ? 'current' : done(i) ? 'done' : i === next ? 'next' : at(i).step ? 'started' : 'todo';
      const button = partButton(i, `run-part ${kind}${changed(i) ? ' changed' : ''}`);
      const mark = `${done(i) ? '✓' : ''}${changed(i) ? '±' : ''}`;
      const word = current ? L.lCurrent : kind === 'next' ? L.lNext : kind === 'started' ? L.lStarted : ' ';
      button.append(element('strong', { textContent: part.short }), element('span', { textContent: mark || word }));
      button.setAttribute('aria-label', [part.title, current && L.lCurrent, kind === 'next' && L.lNext, status(i)].filter(Boolean).join(', '));
      if (current) button.setAttribute('aria-current', 'step');
      const item = element('li', {});
      // The chevron between two parts, for the eye only.
      if (i > 0) {
        const separator = element('span', { className: 'run-sep', textContent: '»' });
        separator.setAttribute('aria-hidden', 'true');
        item.append(separator);
      }
      item.append(button);
      return item;
    }));
  }

  function stepper(index, value, unit, differs, down, up) {
    const box = element('div', { className: differs ? 'run-stepper changed' : 'run-stepper' });
    const button = (action, text, label) => {
      const b = element('button', { type: 'button', className: 'btn', textContent: text });
      Object.assign(b.dataset, { do: action, index });
      b.setAttribute('aria-label', `${label} ${unit}, ${nameOf(index)}`);
      return b;
    };
    const shown = element('p', {});
    shown.append(element('strong', { textContent: value }), element('span', { textContent: unit }));
    box.append(button(down, '−', L.lOneLess), shown, button(up, '+', L.lOneMore));
    return box;
  }

  function setRow(index) {
    const step = PARTS[state.part].steps[index];
    const row = element('div', { className: 'run-set' });
    if (step.reps !== null) row.append(stepper(index, repsOf(index), repsWord(sideOf(index)), repsOf(index) !== step.reps, 'less', 'plus'));
    if (step.loadable && !scaled(index)) {
      const load = loadOf(index);
      row.append(stepper(index, load === null ? '–' : decimal(load), step.pair ? 'kg × 2' : 'kg', load !== step.load, 'lighter', 'heavier'));
      if (step.barbell && load > 0) row.append(barbell(load));
    }
    return row;
  }

  // What to set up during the rest between two parts: the next one, its movements and what they need.
  function setUp() {
    const part = PARTS[nextPart()];
    if (!part) return [];
    const list = (items) => {
      const node = element('ul', { className: 'run-steps-list' });
      node.append(...items.map((textContent) => element('li', { textContent })));
      return node;
    };
    const movements = [...new Set(part.steps.filter((s) => s.kind !== 'rest').map((s) => s.name))];
    // The page's own tiles, copied, showing the bar of this run (#715).
    const gear = part.gear?.cloneNode(true);
    if (gear) {
      gear.hidden = false;
      for (const node of gear.querySelectorAll('[data-bar]')) node.hidden = Number(node.dataset.bar) !== bar();
    }
    return [element('h2', { textContent: `${L.lThen} ${part.title}` }), list(movements),
      ...(gear ? [element('p', { className: 'eyebrow', textContent: L.lEquipment }), gear] : [])];
  }

  const shape = (tag, attributes) => {
    const node = document.createElementNS('http://www.w3.org/2000/svg', tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    return node;
  };

  // The loaded bar (#570), drawn: the same plates on each side, the heaviest against the collar. A bumper plate (10 kg
  // and more) is filled and carries its weight inside; a change plate is outlined, its weight underneath. The sleeves
  // hold a stack of 110, five 20 kg plates, and lengthen for a longer one; the grip between the collars is the widest
  // part, as on a real bar. Each plate is [height, width]. The words are the drawing's accessible name, and are shown
  // when nothing can be drawn: the bar alone, less than the bar, a load no plates make.
  const PLATE = { 20: [82, 18], 15: [74, 16], 10: [64, 14], 5: [46, 11], 2.5: [36, 9], 1.25: [28, 8] };
  const STACK = 110;
  function barbell(load) {
    const words = plates(load);
    const side = [...(PLATES[bar()]?.[load]?.p ?? [])].filter((size) => PLATE[size]).sort((a, b) => b - a);
    if (side.length === 0) return element('p', { className: 'run-plates', textContent: words });
    const sleeve = Math.max(STACK, side.reduce((sum, size) => sum + PLATE[size][1] + 2, 0)) + 4;
    const width = 152 + 2 * sleeve, inner = 4 + sleeve, outer = width - 4 - sleeve;
    const parts = [];
    const add = (tag, attributes, text) => {
      const node = shape(tag, attributes);
      if (text !== undefined) node.textContent = text;
      parts.push(node);
    };
    add('line', { class: 'bb-sleeve', x1: 4, y1: 50, x2: inner, y2: 50 });
    add('line', { class: 'bb-sleeve', x1: outer, y1: 50, x2: width - 4, y2: 50 });
    add('line', { class: 'bb-grip', x1: inner + 6, y1: 50, x2: outer - 6, y2: 50 });
    for (const x of [inner, outer - 6]) add('rect', { class: 'bb-collar', x, y: 41, width: 6, height: 18, rx: 1 });
    let right = outer + 1, left = inner - 1, change = 0;
    for (const size of side) {
      const [height, plate] = PLATE[size];
      const bumper = size >= 10;
      for (const x of [right, left - plate]) {
        add('rect', { class: bumper ? 'bb-plate' : 'bb-plate bb-change', x, y: 50 - height / 2, width: plate, height, rx: 2 });
        const centre = x + plate / 2;
        if (bumper) add('text', { class: 'bb-in', x: centre, y: 50, transform: `rotate(-90 ${centre} 50)`, 'text-anchor': 'middle', 'dominant-baseline': 'central' }, decimal(size));
        else add('text', { class: 'bb-kg', x: centre, y: 102 + (change % 2) * 14, 'text-anchor': 'middle' }, decimal(size));
      }
      if (!bumper) change += 1;
      right += plate + 2;
      left -= plate + 2;
    }
    const svg = shape('svg', { viewBox: `0 0 ${width} ${change ? 122 : 98}`, role: 'img', 'aria-label': words });
    svg.append(...parts);
    const box = element('div', { className: 'run-plates' });
    box.append(svg);
    return box;
  }

  // A round as a disc with a slice for each of its sets, in the colour of the skillset it works, filled once done.
  // Two slices are split on the diagonal.
  function bubble(sets, current) {
    const svg = shape('svg', { viewBox: '0 0 40 40', class: current ? 'run-bubble is-current' : 'run-bubble', 'aria-hidden': 'true' });
    const point = (turn, radius) => `${(20 + radius * Math.sin(turn * 2 * Math.PI)).toFixed(2)} ${(20 - radius * Math.cos(turn * 2 * Math.PI)).toFixed(2)}`;
    svg.append(...sets.map(({ skillset, filled }, n) => {
      const slice = shape('g', { class: [skillset && `family-${skillset}`, filled && 'is-done'].filter(Boolean).join(' ') });
      if (sets.length === 1) {
        slice.append(shape('circle', { class: 'run-fill', cx: 20, cy: 20, r: 17 }), shape('circle', { class: 'run-ring', cx: 20, cy: 20, r: 17 }));
        return slice;
      }
      // The first slice starts at the bottom left.
      const from = 0.625 + n / sets.length, to = from + 1 / sets.length;
      slice.append(shape('path', { class: 'run-fill', d: `M20 20 L${point(from, 17)} A17 17 0 0 1 ${point(to, 17)} Z` }),
        shape('path', { class: 'run-ring', d: `M${point(from, 17)} A17 17 0 0 1 ${point(to, 17)}` }));
      return slice;
    }));
    return svg;
  }

  function renderRounds() {
    const step = stepOf(), node = $('run-round');
    node.hidden = !step.rounds;
    if (!step.rounds) return;
    node.setAttribute('aria-label', L.lRoundOf.replace('{0}', step.round).replace('{1}', step.rounds));
    node.replaceChildren(...Array.from({ length: step.rounds }, (_, r) => bubble(PARTS[state.part].steps
      .map((set, index) => ({ kind: set.kind, round: set.round, skillset: set.skillset, filled: index < at().step && !at().skipped[index] }))
      .filter((set) => set.kind !== 'rest' && set.round === r + 1), step.round === r + 1)));
  }

  function renderStep() {
    const part = PARTS[state.part], step = stepOf(), paused = at().paused;
    renderParts();
    renderRounds();
    $('run-title').textContent = part.title;
    $('run-phase').textContent = paused ? L.lPaused : at().prep ? L.lReady : step.kind === 'rest' ? L.lRest : L.lGo;
    // A rest shows its countdown alone.
    const advising = at().advice;
    if (advising) $('run-phase').textContent = L.lFailed;
    $('run-name').textContent = nameOf(at().step);
    $('run-name').hidden = step.kind === 'rest' && step.seconds !== null;
    const variant = scaled(at().step), box = boxOf(at().step);
    // #995: a movement done one side after the other says its set, and under the steppers which number to note.
    const sided = step.reps !== null && sideOf(at().step) !== null;
    $('run-target').textContent = step.kind === 'rest' ? '' : sided ? result(at().step).replace(/(\d) (?=kg|cm)|× /g, (found) => found.replace(' ', '\u00a0')) : variant ? (box === null ? '' : `${decimal(box)} cm`) : step.detail;
    // A variant says its place on the ladder and offers the way back to the planned movement (#305).
    $('run-variant').hidden = !variant;
    if (variant) {
      $('run-position').textContent = L.lPosition.replace('{0}', rungOf(at().step) + 1).replace('{1}', step.ladder.length);
      $('run-back-text').textContent = L.lBackTo.replace('{0}', step.name);
      $('run-back').setAttribute('aria-label', L.lBackTo.replace('{0}', step.name));
    }
    const asking = at().asking;
    if (asking) $('run-phase').textContent = L.lSetDone;
    const correctable = step.kind !== 'rest' && (step.reps !== null || step.loadable) && !advising && !asking;
    $('run-sets').replaceChildren(...(correctable ? [setRow(at().step)] : step.between ? setUp() : []));
    // A copy of the page kept before #995 has no such line.
    if ($('run-sides')) $('run-sides').hidden = !(correctable && sided);
    renderAdvice(step);
    renderReserve(step);
    // Easier and harder, each only where the ladder goes that way (#305).
    const rung = step.ladder && !advising && !asking ? rungOf(at().step) : null;
    const down = rung === null ? null : step.ladder[rung - 1] ?? null, up = rung === null ? null : step.ladder[rung + 1] ?? null;
    $('run-scale').hidden = !down && !up;
    $('run-easier').hidden = !down;
    $('run-harder').hidden = !up;
    $('run-easier-name').textContent = down ?? '';
    $('run-harder-name').textContent = up ?? '';
    $('run-easier').setAttribute('aria-label', down ? `${L.lEasier} : ${down}` : L.lEasier);
    $('run-harder').setAttribute('aria-label', up ? `${L.lHarder} : ${up}` : L.lHarder);
    $('run-target').classList.toggle('prewrap', step.kind === 'free');
    // A WOD (ADR 0049): what it asks, its lines, and only « Terminé »: the box's clock times it.
    const wod = step.kind === 'wod';
    $('run-wod-note').hidden = !wod;
    $('run-wod').hidden = !wod;
    $('run-wod').replaceChildren(...(wod && part.lines ? [...part.lines.cloneNode(true).children] : []));
    $('run-row').hidden = wod;

    // The step that really comes next, rests included, shown as a ghost of the card. The rest between two parts
    // already says what follows it.
    $('run-next').hidden = step.between || advising || asking;
    const after = part.steps[at().step + 1], following = nextPart();
    $('run-next-name').textContent = after ? after.name : wod && following < 0 ? L.lScore : `${L.lEnd} ${part.title}`;
    $('run-next-detail').textContent = after
      ? (after.kind === 'rest' ? (after.seconds ? clock(after.seconds) : '') : planned(at().step + 1))
      : following < 0 ? L.lThenRecap : `${L.lThen} ${PARTS[following].title}`;

    // Yellow moves forward; blue starts a timer.
    const starts = step.kind !== 'rest' && (at().prep || (step.kind === 'timed' && at().left === null));
    const main = $('run-main');
    main.hidden = advising || asking;
    $('run-fail').hidden = !step.force || advising || asking;
    main.textContent = at().prep ? L.lNow
      : step.kind === 'rest' ? L.lContinue
      : step.kind === 'timed' ? (at().left === null ? L.lStart : L.lFinished)
      : wod ? L.lWodDone
      : L.lSetDone;
    main.classList.toggle('btn-primary', !starts);
    main.classList.toggle('btn-timer-solid', starts);
    const toggle = $('run-pause'), icon = toggle.querySelector('use');
    toggle.setAttribute('aria-label', paused ? L.lResume : L.lPause);
    // The same versioned sprite, another symbol.
    icon.setAttribute('href', icon.getAttribute('href').replace(/#.*/, paused ? '#i-play' : '#i-pause'));
    $('run-more').disabled = step.kind !== 'rest' || !step.seconds;
    $('run-skip').disabled = step.kind === 'rest' || advising || asking;
    $('run-undo').disabled = workBefore(state.part, at().step) === null;
  }

  // What to do after a failed attempt of a PR session (#570): retry the same load once, lower it, or stop the lift. A
  // retry that fails again, or a lower load that does, offers no retry.
  function renderAdvice(step) {
    const searching = PARTS[state.part].search && step.kind === 'set';
    const hint = at().advice || at().asking ? '' : step.retry ? L.lRetryHint : step.lowered ? L.lLowerHint
      : !searching ? '' : step.more !== undefined ? L.lSearchAdded.replace('{0}', decimal(step.more)) : step.search ? L.lSearchFirst : L.lSearchWarmup;
    $('run-hint').textContent = hint;
    $('run-hint').hidden = !hint;
    $('run-advice').hidden = !at().advice;
    if (!at().advice) return;
    const load = loadOf(at().step), tried = step.retry || step.lowered;
    $('run-advice-title').textContent = L.lFailedAttempt.replace('{0}', decimal(load));
    $('run-advice-text').textContent = tried ? L.lFailedAdviceRetried : L.lFailedAdvice;
    const choice = (text, action, index, primary) => {
      const button = element('button', { type: 'button', className: primary ? 'btn btn-primary' : 'btn', textContent: text });
      Object.assign(button.dataset, { do: action, index });
      return button;
    };
    const lower = lowerings(load);
    $('run-advice-choices').replaceChildren(
      ...(tried ? [] : [choice(L.lRetry.replace('{0}', decimal(load)), 'retry', '', true)]),
      ...lower.map((option, n) => choice(L.lLower.replace('{0}', decimal(option.load)).replace('{1}', option.percent), 'lower', option.load, tried && n === 0)),
      choice(L.lStopLift, 'end', ''));
  }

  // The reps left after a set of the search, and the way to stop it (#571).
  function renderReserve(step) {
    const asking = at().asking;
    $('run-reserve').hidden = !asking;
    if (asking) {
      $('run-reserve-values').replaceChildren(...[0, 1, 2, 3, 4, 5].map((n) => {
        const button = element('button', { type: 'button', className: 'btn', textContent: n === 5 ? '5+' : String(n) });
        Object.assign(button.dataset, { do: 'reserve', index: n });
        button.setAttribute('aria-label', (n === 5 ? L.lReserveAriaMax : n > 1 ? L.lReserveAriaMany : L.lReserveAria).replace('{0}', n));
        return button;
      }));
    }
    $('run-stop').hidden = !PARTS[state.part].search || !(step.search || (step.kind === 'rest' && step.extra)) || asking || at().advice;
  }

  // The minutes of the run so far, from its start (the end is taken when the form is sent, ADR 0061); none for a run that
  // was not begun or has kept for more than a day.
  const runMinutes = () => {
    const minutes = state.started ? Math.round((Date.now() - state.started) / 60000) : 0;
    return minutes >= 1 && minutes <= 1440 ? minutes : null;
  };
  // #906: the duration that counts at the end of the run, typed or from the run, and where it comes from.
  function renderDuration() {
    const minutes = state.typed ?? runMinutes();
    $('run-duration-card').hidden = false;
    $('run-duration-line').hidden = minutes === null;
    $('run-duration-none').hidden = minutes !== null;
    $('run-duration-min').textContent = minutes ?? '';
    const source = $('run-duration-source');
    source.textContent = state.typed ? source.dataset.typed : source.dataset.run;
    const change = $('run-duration-change');
    change.textContent = minutes === null ? change.dataset.add : change.dataset.change;
    $('run-typed').value = state.typed ?? '';
  }

  function render() {
    for (const screen of ['start', 'step', 'score', 'end', 'duration']) $(`run-${screen}`).hidden = state.screen !== screen;
    renderScores();
    if (state.screen === 'start') {
      list($('run-overview'), (i) => (PARTS[i].changes ? [PARTS[i].changes.content.cloneNode(true)] : []));
      // #909: a run begun keeps its plan; the suggestion, and the way to undo an adjustment, are for before it.
      const prep = [...$('run-start').querySelectorAll('[data-prep]')];
      for (const node of prep) node.hidden = Boolean(state.started);
      if (prep.length) $('run-begin').classList.toggle('btn-primary', Boolean(state.started) || !prep.some((node) => node.matches('.btn-primary')));
      $('run-problem').hidden = !L.lProblem;
      $('run-problem').firstElementChild.textContent = L.lProblem ?? '';
      $('run-begin').textContent = state.started ? L.lAgain : L.lBegin;
      // The bar of this run: its name, its plates, and its segment in the choice.
      for (const node of $('run-start').querySelectorAll('[data-bar]')) node.hidden = Number(node.dataset.bar) !== bar();
      for (const radio of $('run-start').querySelectorAll('input[name=bar]')) radio.checked = Number(radio.value) === bar();
    }
    if (state.screen === 'end') {
      $('run-end-score').hidden = scoring().length === 0;
      $('run-end-parts').hidden = scoring().length > 0;
      list($('run-summary'), recap, 'card stack-sm');
      wireTileArrows($('run-summary'));
      renderFailed();
      renderFound();
      renderDuration();
    }
    if (state.screen === 'duration') window.scrollTo(0, 0);
    if (state.screen === 'step') renderStep();
    tick();
  }

  // The scores of the WODs done (ADR 0049): a card each, with the fields of the form for its type. A WOD not done has its
  // card hidden and disabled, so that nothing of it is posted. What is typed is kept with the progress.
  const CARDS = [...document.querySelectorAll('[data-score]')];
  const cardOf = (i) => CARDS.find((card) => Number(card.dataset.score) === i);
  const fields = () => $('run-score').querySelectorAll('input[name]');
  for (const input of fields()) {
    const kept = state.scores[input.name];
    if (kept === undefined) continue;
    if (input.type === 'radio') input.checked = input.value === kept;
    else input.value = kept;
  }
  // The time of a For Time, typed as digits (#812), as in steps.js: 1342 reads 13:42, and 1:75 is 2:15 once the field is
  // left. The minutes and the seconds stay fields of their own, kept and posted as before; a page kept from before has
  // only these two.
  for (const time of $('run-score').querySelectorAll('[data-time]')) {
    const box = time.closest('[data-type]');
    const parts = [box.querySelector('[data-min]'), box.querySelector('[data-sec]')];
    const secondsOf = (typed) => Number(typed.slice(0, -2)) * 60 + Number(typed.slice(-2));
    if (parts.some((part) => part.value !== '')) time.value = clock(Number(parts[0].value) * 60 + Number(parts[1].value));
    time.addEventListener('input', () => {
      const typed = time.value.replace(/\D/g, '').replace(/^0+/, '').slice(0, 5);
      time.value = typed ? `${typed.slice(0, -2) || '0'}:${typed.slice(-2).padStart(2, '0')}` : '';
      time.setSelectionRange(time.value.length, time.value.length);
      const total = secondsOf(typed);
      [parts[0].value, parts[1].value] = typed ? [String(Math.floor(total / 60)), String(total % 60)] : ['', ''];
      for (const part of parts) state.scores[part.name] = part.value;
      save();
    });
    time.addEventListener('change', () => {
      if (time.value !== '') time.value = clock(secondsOf(time.value.replace(/\D/g, '')));
    });
  }
  let scoreErrors = [];
  const digits = (text) => /^\d{1,5}$/.test(text);
  const count = (text) => (text === '' ? 0 : digits(text) ? Number(text) : null);

  // An AMRAP's extra reps: the sum of its tiles, 0 on « Tour complet » (#521); typed when it has no tile.
  function extraOf(card) {
    const typed = card.querySelector('[data-extra-reps]');
    if (typed) return count(typed.value.trim());
    if (card.querySelector('input[value="full"]').checked) return 0;
    return [...card.querySelectorAll('[data-count]')].filter((tile) => Number(tile.dataset.count) > 0)
      .reduce((sum, tile) => (sum === null || count(tile.value.trim()) === null ? null : sum + count(tile.value.trim())), 0);
  }

  function renderScores() {
    const asked = scoring();
    for (const card of CARDS) {
      const shown = asked.includes(Number(card.dataset.score));
      card.hidden = !shown;
      card.querySelector('fieldset').disabled = !shown;
      const extra = card.querySelector('[data-extra]');
      if (extra) extra.value = String(extraOf(card) ?? 0);
    }
    const errors = scoreErrors;
    $('run-score-errors').hidden = errors.length === 0;
    $('run-score-count').textContent = errors.length === 1 ? L.lMissingOne : L.lMissingOther.replace('{0}', errors.length);
    $('run-score-list').replaceChildren(...errors.map(({ card, field, text }) => {
      const link = element('a', { href: `#${field.id}`, textContent: `${card.dataset.title} : ${text}` });
      const item = element('li', {});
      item.append(link);
      return item;
    }));
    for (const card of CARDS) {
      const error = errors.find((e) => e.card === card);
      const message = card.querySelector('[data-error]');
      message.hidden = !error;
      message.querySelector('span').textContent = error?.text ?? '';
      for (const input of card.querySelectorAll('input:not([type=hidden])')) {
        if (error && error.fields.includes(input)) input.setAttribute('aria-invalid', 'true');
        else input.removeAttribute('aria-invalid');
      }
    }
  }

  // The rules of the session form (SessionInput), for the message of each card: the server checks them again.
  function problemOf(card) {
    const box = card.querySelector('[data-type]');
    const value = (selector) => box.querySelector(selector)?.value.trim() ?? '';
    if (box.dataset.type === 'amrap') {
      const rounds = box.querySelector('[data-rounds]');
      if (count(rounds.value.trim()) === null) return { text: L.lERounds, fields: [rounds] };
      const typed = box.querySelector('[data-extra-reps]');
      if (typed && count(typed.value.trim()) === null) return { text: L.lEExtra, fields: [typed] };
      if (!typed && !box.querySelector('input[value="full"]').checked) {
        const wrong = [...box.querySelectorAll('[data-count]')].find((tile) => Number(tile.dataset.count) > 0
          && (count(tile.value.trim()) === null || count(tile.value.trim()) > Number(tile.dataset.count)));
        if (wrong) return { text: L.lELast.replace('{0}', wrong.dataset.name).replace('{1}', wrong.dataset.of), fields: [wrong] };
      }
      return count(rounds.value.trim()) === 0 && extraOf(box) === 0 ? { text: L.lEScore, fields: [rounds.type === 'hidden' ? typed : rounds] } : null;
    }
    if (box.dataset.type === 'fortime') {
      const capped = box.querySelector('input[value="capped"]')?.checked;
      if (capped) {
        const reps = box.querySelector('[data-capreps]');
        if (reps.value.trim() === '') return { text: L.lECapreps, fields: [reps] };
        // At least 1 rep is missing; a page kept from before #749 asks the reps done, 0 or more.
        const given = count(reps.value.trim());
        return given === null || given < Number(reps.dataset.least ?? 0) ? { text: L.lECaprepsInvalid, fields: [reps] } : null;
      }
      const typed = box.querySelector('[data-time]');
      const time = typed ? [typed] : [box.querySelector('[data-min]'), box.querySelector('[data-sec]')];
      const [minutes, seconds] = [value('[data-min]'), value('[data-sec]')];
      if (minutes === '' && seconds === '') return { text: L.lETime, fields: time };
      if (count(minutes) === null || count(seconds) === null || count(seconds) > 59) return { text: L.lETimeInvalid, fields: time };
      const total = count(minutes) * 60 + count(seconds);
      if (total < 1 || total > 35999) return { text: L.lETimeRange, fields: time };
      return box.dataset.cap && total > Number(box.dataset.cap) ? { text: L.lETimeCap, fields: time } : null;
    }
    const total = box.querySelector('[data-total]');
    if (total.value.trim() === '') return Number(box.dataset.sum) > 0 ? null : { text: L.lEResult, fields: [total] };
    return digits(total.value.trim()) && Number(total.value.trim()) >= 1 ? null : { text: L.lETotal, fields: [total] };
  }

  const checkScores = () => scoring().map((i) => cardOf(i)).filter(Boolean)
    .map((card) => ({ card, problem: problemOf(card) })).filter(({ problem }) => problem)
    .map(({ card, problem }) => ({ card, ...problem, field: problem.fields[0] }));

  // A WOD's score as its card will show it: "6t + 12", "4:48", "Cap + 38 reps manquantes", "113 reps".
  function scoreText(i) {
    const card = cardOf(i);
    if (!card) return '';
    const box = card.querySelector('[data-type]');
    const reps = (n) => (n === 1 ? L.lScoreRep : L.lScoreReps).replace('{0}', n);
    if (box.dataset.type === 'amrap') {
      const rounds = count(box.querySelector('[data-rounds]').value.trim()) ?? 0, extra = extraOf(box) ?? 0;
      return rounds === 0 ? reps(extra) : extra === 0 ? L.lScoreRounds.replace('{0}', rounds) : L.lScoreExtra.replace('{0}', rounds).replace('{1}', extra);
    }
    if (box.dataset.type === 'fortime') {
      if (box.querySelector('input[value="capped"]')?.checked) {
        const atCap = count(box.querySelector('[data-capreps]').value.trim()) ?? 0;
        return (atCap === 1 ? L.lScoreCapOne : L.lScoreCapOther).replace('{0}', atCap);
      }
      const total = (count(box.querySelector('[data-min]').value.trim()) ?? 0) * 60 + (count(box.querySelector('[data-sec]').value.trim()) ?? 0);
      return clock(total);
    }
    const total = box.querySelector('[data-total]').value.trim();
    return reps(total === '' ? Number(box.dataset.sum) : Number(total));
  }

  // What is typed is kept with the progress, and the extra reps follow the tiles.
  const remember = (event) => {
    const input = event.target;
    if (!input.closest?.('#run-score') || !input.name) return;
    if (input.type !== 'radio' || input.checked) state.scores[input.name] = input.value;
    const card = input.closest('[data-score]');
    const extra = card?.querySelector('[data-extra]');
    if (extra) extra.value = String(extraOf(card) ?? 0);
    save();
  };
  root.addEventListener('input', remember);
  root.addEventListener('change', remember);

  // One beep for each second: a double one at ten seconds, then the countdown.
  let heard = '';
  function beep(seconds, duration, target) {
    const now = `${state.part}:${at().step}:${at().prep}:${seconds}`;
    if (at().paused || !at().endsAt || now === heard) return;
    heard = now;
    if (seconds > 0 && seconds <= countdown) beeps.count();
    else if (seconds === 10 && duration > 10) beeps.warn();
    // A loaded hold has held its planned time: the rest of it is a bonus.
    else if (target && seconds === duration - target) beeps.warn();
  }

  // A timer has run out: the high beep starts what comes next.
  function finish() {
    navigator.vibrate?.([200, 100, 200]);
    beeps.go();
    if (at().prep) return effort();
    // A new part waits for the athlete to start it: it may not be set up yet.
    const rested = stepOf().kind === 'rest' && !stepOf().between;
    advance();
    // The countdown of the rest has already announced the effort that follows it.
    if (rested && !done(state.part) && stepOf().kind === 'timed') effort();
  }

  // Planned time, not the clock's: that of every step passed, plus what a running timer has used of its own.
  const plannedTime = (steps) => steps.reduce((sum, step) => sum + step.cost, 0);
  function gauge() {
    // The sets added after a failure are part of it, those a lift ended early left out.
    const TOTAL = PARTS.reduce((sum, part, i) => sum + plannedTime(part.steps.slice(0, end(i))), 0);
    $('run-gauge').hidden = TOTAL === 0;
    const spent = PARTS.reduce((sum, part, i) => {
      const { step, left: stored, endsAt, prep } = at(i);
      const now = part.steps[step];
      const remaining = endsAt ? Math.max(0, Math.ceil((endsAt - Date.now()) / 1000)) : stored;
      return sum + plannedTime(part.steps.slice(0, step)) + (now?.seconds && !prep && remaining !== null ? Math.min(now.seconds, Math.max(0, (now.max ?? now.seconds) - remaining)) : 0);
    }, 0);
    // While a first-PR search runs, its length is not known: the time spent is told, with no total.
    const searching = PARTS.some((part, i) => part.search && !done(i));
    $('run-progress').hidden = searching;
    $('run-expected').hidden = searching;
    $('run-progress').value = TOTAL ? spent / TOTAL : 0;
    $('run-elapsed').textContent = searching ? clock(spent) : `${clock(spent)}/${clock(TOTAL)}`;
    // Now plus what is left: running late pushes it back, a skipped set brings it forward.
    const finish = new Date(Date.now() + (TOTAL - spent) * 1000);
    $('run-expected').textContent = L.lFinish.replace('{0}', finish.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' }));
  }

  function tick() {
    if (state.screen !== 'step') return;
    gauge();
    const step = stepOf();
    $('run-timer').hidden = !step.seconds;
    if (!step.seconds) return;
    const seconds = left() ?? (step.max ?? step.seconds);
    $('run-timer').textContent = at().prep ? seconds : clock(seconds);
    beep(seconds, at().prep ? countdown : (step.max ?? step.seconds), at().prep || !step.max ? undefined : step.seconds);
    if (seconds === 0) {
      finish();
      save();
      render();
    }
  }

  // The screen stays on while the run is open, where the browser allows it.
  const awake = () => { if (document.visibilityState === 'visible') navigator.wakeLock?.request('screen').catch(() => {}); };
  document.addEventListener('visibilitychange', awake);
  awake();

  // The done steps, by their place among all the steps of the session, as the server counts them. Added whenever the
  // form is read, by the outbox or by a plain post.
  $('run-finish').addEventListener('formdata', ({ formData }) => {
    formData.append('startedAt', state.started ?? '');
    // Taken here, when the form is read, so that a run saved later from the outbox is not lengthened (ADR 0061).
    formData.append('endedAt', Date.now());
    let step = 0, n = 0;
    PARTS.forEach((part, i) => part.steps.forEach((s, index) => {
      // The rests between parts and between Force sets are the page's alone: the server does not count them.
      if (s.between || s.betweenSets) return;
      // A set added after a failed attempt follows the last step of the page, which it is reported by.
      if (s.extra) {
        if (s.kind !== 'rest' && index < at(i).step && !at(i).skipped[index]) {
          formData.append(`results[${n}].Step`, step - 1);
          formData.append(`results[${n}].Extra`, 'true');
          formData.append(`results[${n}].Reps`, repsOf(index, i) ?? '');
          formData.append(`results[${n}].Load`, loadOf(index, i) ?? '');
          if (at(i).failed[index]) formData.append(`results[${n}].Failed`, 'true');
          if (at(i).rir[index] !== undefined) formData.append(`results[${n}].Reserve`, at(i).rir[index]);
          n += 1;
        }
        return;
      }
      if (s.kind !== 'rest' && index < at(i).step && !at(i).skipped[index]) {
        formData.append(`results[${n}].Step`, step);
        if (at(i).failed[index]) formData.append(`results[${n}].Failed`, 'true');
        if (at(i).rir[index] !== undefined) formData.append(`results[${n}].Reserve`, at(i).rir[index]);
        formData.append(`results[${n}].Reps`, repsOf(index, i) ?? '');
        formData.append(`results[${n}].Load`, loadOf(index, i) ?? '');
        if (scaled(index, i)) formData.append(`results[${n}].Movement`, nameOf(index, i));
        formData.append(`results[${n}].Seconds`, at(i).held?.[index] ?? '');
        n += 1;
      }
      step += 1;
    }));
  });

  // A bar chosen closes the choice: with a tap at once, with the keyboard once the arrows have left the segments.
  const bars = $('run-bars');
  function closeBars() {
    bars.hidden = true;
    const button = root.querySelector('[data-do=bar]');
    button.setAttribute('aria-expanded', 'false');
    button.focus();
  }
  bars?.addEventListener('change', (event) => {
    state.bar = Number(event.target.value);
    save();
    render();
  });
  bars?.addEventListener('click', (event) => { if (event.target.matches('input') && event.detail > 0) closeBars(); });
  bars?.addEventListener('keydown', (event) => { if (['Enter', 'Escape'].includes(event.key)) closeBars(); });

  root.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    actions[button.dataset.do](Number(button.dataset.part), Number(button.dataset.index));
    save();
    render();
    if (button.dataset.do === 'scored' && scoreErrors.length) $('run-score-errors').focus();
    if (button.dataset.do !== 'scored') scoreErrors = [];
  });
  // Quitting a begun run drops its progress, so it is asked first. A validation waiting in the outbox is not lost.
  const leave = $('run-leave');
  let destination;
  for (const quit of document.querySelectorAll('[data-quit]')) quit.addEventListener('click', (event) => {
    if (!state.started || !document.querySelector('[data-outbox-pending="run"]').hidden) return;
    event.preventDefault();
    destination = quit.href;
    leave.returnValue = '';
    leave.showModal();
  });
  leave.addEventListener('close', () => {
    if (leave.returnValue !== 'leave') return;
    // Started afresh on screen too: a page brought back by « previous » must not keep it again.
    state = fresh();
    PARTS.forEach((part, i) => { part.steps = BASE[i].slice(); });
    render();
    try { localStorage.removeItem(KEY); } catch { /* nothing was kept */ }
    location.assign(destination);
  });
  // « Chercher ma séance Polar » (#903, ADR 0061): the server checks Polar at once and answers what the card holds, the
  // run's workout ticked, or « Pas encore là » with a retry. Offline nothing is offered, and the session is saved as
  // without a watch; none of it holds « Valider » back.
  const watch = $('run-watch');
  if (watch) {
    const off = document.querySelector('[data-net="off"]');
    const showWatch = () => {
      const found = watch.querySelector('input[name=workout]');
      watch.hidden = !found && (!navigator.onLine || (off !== null && !off.hidden));
    };
    for (const event of ['chalker:offline', 'chalker:online']) document.addEventListener(event, showWatch);
    for (const event of ['offline', 'online']) window.addEventListener(event, showWatch);
    showWatch();
    watch.addEventListener('click', async (event) => {
      const button = event.target.closest('[data-watch-search]');
      if (!button || button.disabled) return;
      // Before it is disabled, which takes the focus away.
      const focused = document.activeElement === button;
      const searching = document.createElement('p');
      searching.className = 'muted';
      searching.textContent = button.dataset.searching;
      watch.querySelector('[data-watch-said]')?.remove();
      button.closest('.btn-row').before(searching);
      button.disabled = true;
      const token = $('run-finish').querySelector('input[name="__RequestVerificationToken"]');
      let answer = null;
      try {
        const response = await fetch(watch.dataset.watch, {
          method: 'POST',
          body: new URLSearchParams([[token.name, token.value], ['startedAt', state.started ?? ''], ['endedAt', Date.now()]]),
          redirect: 'manual',
          cache: 'no-store',
          signal: AbortSignal.timeout(15000),
        });
        if (response.ok) answer = new DOMParser().parseFromString(await response.text(), 'text/html').body;
      } catch { /* no answer: « Pas encore là », as when nothing is found */ }
      watch.replaceChildren(...(answer ?? $('run-watch-later').content.cloneNode(true)).childNodes);
      if (focused) watch.querySelector('input, button')?.focus();
      showWatch();
    });
  }

  $('run-plan').hidden = true;
  root.hidden = false;
  setInterval(tick, 100);
  render();
})();
