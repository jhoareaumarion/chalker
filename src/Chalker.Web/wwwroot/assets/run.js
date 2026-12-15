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
  const PARTS = [...document.querySelectorAll('[data-part]')].map((part) => ({
    short: part.dataset.short,
    title: part.dataset.title,
    // What a line says of a bar holds for that bar alone (#340).
    equipment: [...part.querySelectorAll('[data-part-equipment] li')].map((item) => ({ text: item.textContent, bar: number(item.dataset.bar) })),
    steps: [...part.querySelectorAll('[data-step]')].map((step) => {
      const d = step.dataset;
      return { kind: d.kind, name: d.name, detail: d.detail, reps: number(d.reps), load: number(d.load), loadable: d.loadable === 'true', pair: d.pair === 'true', barbell: d.barbell === 'true', between: d.between === 'true',
        seconds: number(d.seconds), max: number(d.max), cost: Number(d.cost), round: Number(d.round), rounds: number(d.rounds), skillset: d.skillset };
    }),
  }));

  // What to put on each bar for each load it can take (#333), written by the page. The bar is the profile's until
  // another is chosen for this run (#340), kept with its progress.
  const PLATES = JSON.parse(L.plates || '{}');
  const bar = () => state.bar ?? Number(L.barKg);
  const plates = (load) => PLATES[bar()]?.[load] ?? (load < bar() ? L.lPlatesBelow : L.lPlatesInexact);

  const KEY = `chalker-run:${L.key}`;
  const fresh = () => ({ part: 0, screen: 'start', started: null, parts: PARTS.map(() => ({ step: 0, left: null, endsAt: null, paused: false, skipped: {}, reps: {}, loads: {}, held: {} })) });
  let state = fresh();
  try {
    const kept = JSON.parse(localStorage.getItem(KEY));
    if (kept?.parts.length === PARTS.length) state = kept;
  } catch { /* nothing kept, or unreadable: start again */ }
  // A refused validation says why on the first screen. A done part has no screen of its own.
  if (L.lProblem || (state.screen === 'step' && state.parts[state.part].step >= PARTS[state.part].steps.length)) state.screen = 'start';
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* the run goes on, unsaved */ } };

  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const decimal = (value) => String(value).replace('.', ',');
  const at = (i = state.part) => state.parts[i];
  const stepOf = (i = state.part) => PARTS[i].steps[at(i).step];
  const done = (i) => at(i).step >= PARTS[i].steps.length;
  const skips = (i) => Object.keys(at(i).skipped).length;
  // What was done: the plan's reps and load until corrected with − and +.
  const repsOf = (index, i = state.part) => at(i).reps?.[index] ?? PARTS[i].steps[index].reps;
  // A changed load holds for the later sets of the same movement.
  function loadOf(index, i = state.part) {
    const steps = PARTS[i].steps;
    for (let j = index; j >= 0; j -= 1) {
      if (steps[j].name === steps[index].name && at(i).loads?.[j] !== undefined) return at(i).loads[j];
    }
    return steps[index].load;
  }
  const changed = (i) => skips(i) > 0 || PARTS[i].steps.some((step, index) => step.kind !== 'rest'
    && (repsOf(index, i) !== step.reps || (step.load !== null && loadOf(index, i) !== step.load)));
  const target = (step, reps = step.reps, load = step.load) => [reps && `${reps} ${L.lReps}`, load !== null && `${step.pair ? '2 × ' : ''}${decimal(load)} kg`,
    step.seconds && clock(step.seconds), step.kind !== 'free' && step.detail].filter(Boolean).join(' · ');
  const planned = (index, i = state.part) => target(PARTS[i].steps[index], repsOf(index, i), loadOf(index, i));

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
    Object.assign(at(), { step: PARTS[state.part].steps.length, reopened: false });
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
  // The last set of a part leads to the next one, and the last part to the recap.
  const advance = (skipped = false) => {
    const step = stepOf();
    if (skipped) at().skipped[at().step] = true;
    else delete at().skipped[at().step];
    if (!skipped && step.max && at().left !== null && !at().prep) (at().held ??= {})[at().step] = Math.max(0, step.max - left());
    at().step += 1;
    at().reopened = false;
    enter();
    if (!done(state.part)) return;
    const next = nextPart();
    if (next < 0) state.screen = 'end';
    else go(next);
  };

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
      if (i < 0) state.screen = 'end'; else go(i);
    },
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
      const previous = workBefore(state.part, at().step);
      if (previous === null) return;
      clear();
      delete at().skipped[previous];
      Object.assign(at(), { step: previous, reopened: false });
    },
    skip() { advance(true); },
    less(part, index) { (at().reps ??= {})[index] = Math.max(0, repsOf(index) - 1); },
    plus(part, index) { (at().reps ??= {})[index] = repsOf(index) + 1; },
    // The first press on a load the plan did not give proposes 12,5 kg.
    lighter(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? 12.5 : Math.max(0, loadOf(index) - 2.5); },
    heavier(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? 12.5 : loadOf(index) + 2.5; },
    main() {
      const step = stepOf();
      if (step.kind === 'rest') {
        // Passing a rest jumps to its countdown; pressed again, to its end.
        if (step.seconds && left() > countdown) run(countdown);
        else finish();
      } else if (at().prep) { beeps.go(); effort(); }
      else if (step.kind === 'timed' && at().left === null) prepare();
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

  function list(node, details = () => []) {
    node.replaceChildren(...PARTS.map((part, i) => {
      const item = element('li', {});
      const button = partButton(i, 'btn run-part-row');
      button.append(element('strong', { textContent: part.title }), element('span', { textContent: status(i) }));
      item.append(button, ...details(i).map((text) => element('p', { className: 'muted', textContent: text })));
      return item;
    }));
  }

  // What was done in a part, a line a movement.
  function recap(i) {
    const lines = {};
    let missing = 0;
    PARTS[i].steps.forEach((step, index) => {
      if (step.kind === 'rest') return;
      if (index >= at(i).step) { missing += 1; return; }
      const what = at(i).skipped[index] ? L.lSkipped : planned(index, i) || L.lDoneOne;
      (lines[step.name] ??= []).push(what);
    });
    const shown = Object.entries(lines).map(([name, sets]) => `${name} : ${sets.join(', ')}`);
    return missing ? [...shown, `${L.lMissing} ${missing}`] : shown;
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
      b.setAttribute('aria-label', `${label} ${unit}, ${PARTS[state.part].steps[index].name}`);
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
    if (step.reps !== null) row.append(stepper(index, repsOf(index), L.lReps, repsOf(index) !== step.reps, 'less', 'plus'));
    if (step.loadable) {
      const load = loadOf(index);
      row.append(stepper(index, load === null ? '–' : decimal(load), step.pair ? 'kg × 2' : 'kg', load !== step.load, 'lighter', 'heavier'));
      if (step.barbell && load > 0) row.append(element('p', { className: 'run-plates', textContent: plates(load) }));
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
    const equipment = part.equipment.filter((item) => item.bar === null || item.bar === bar()).map((item) => item.text);
    return [element('h2', { textContent: `${L.lThen} ${part.title}` }), list(movements),
      ...(equipment.length ? [element('p', { className: 'eyebrow', textContent: L.lEquipment }), list(equipment)] : [])];
  }

  const shape = (tag, attributes) => {
    const node = document.createElementNS('http://www.w3.org/2000/svg', tag);
    for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
    return node;
  };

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
    $('run-name').textContent = step.name;
    $('run-name').hidden = step.kind === 'rest' && step.seconds !== null;
    $('run-target').textContent = step.kind === 'rest' ? '' : step.detail;
    const correctable = step.kind !== 'rest' && (step.reps !== null || step.loadable);
    $('run-sets').replaceChildren(...(correctable ? [setRow(at().step)] : step.between ? setUp() : []));
    $('run-target').classList.toggle('prewrap', step.kind === 'free');

    // The step that really comes next, rests included, shown as a ghost of the card. The rest between two parts
    // already says what follows it.
    $('run-next').hidden = step.between;
    const after = part.steps[at().step + 1], following = nextPart();
    $('run-next-name').textContent = after ? after.name : `${L.lEnd} ${part.title}`;
    $('run-next-detail').textContent = after
      ? (after.kind === 'rest' ? (after.seconds ? clock(after.seconds) : '') : planned(at().step + 1))
      : following < 0 ? L.lThenRecap : `${L.lThen} ${PARTS[following].title}`;

    // Yellow moves forward; blue starts a timer.
    const starts = step.kind !== 'rest' && (at().prep || (step.kind === 'timed' && at().left === null));
    const main = $('run-main');
    main.textContent = at().prep ? L.lNow
      : step.kind === 'rest' ? L.lContinue
      : step.kind === 'timed' ? (at().left === null ? L.lStart : L.lFinished)
      : L.lSetDone;
    main.classList.toggle('btn-primary', !starts);
    main.classList.toggle('btn-timer-solid', starts);
    const toggle = $('run-pause'), icon = toggle.querySelector('use');
    toggle.setAttribute('aria-label', paused ? L.lResume : L.lPause);
    // The same versioned sprite, another symbol.
    icon.setAttribute('href', icon.getAttribute('href').replace(/#.*/, paused ? '#i-play' : '#i-pause'));
    $('run-more').disabled = step.kind !== 'rest' || !step.seconds;
    $('run-skip').disabled = step.kind === 'rest';
    $('run-undo').disabled = workBefore(state.part, at().step) === null;
  }

  function render() {
    for (const screen of ['start', 'step', 'end']) $(`run-${screen}`).hidden = state.screen !== screen;
    if (state.screen === 'start') {
      list($('run-overview'));
      $('run-problem').hidden = !L.lProblem;
      $('run-problem').firstElementChild.textContent = L.lProblem ?? '';
      $('run-begin').textContent = state.started ? L.lAgain : L.lBegin;
      // The bar of this run: its name, its plates, and its segment in the choice.
      for (const node of $('run-start').querySelectorAll('[data-bar]')) node.hidden = Number(node.dataset.bar) !== bar();
      for (const radio of $('run-start').querySelectorAll('input[name=bar]')) radio.checked = Number(radio.value) === bar();
    }
    if (state.screen === 'end') list($('run-summary'), recap);
    if (state.screen === 'step') renderStep();
    tick();
  }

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
  const TOTAL = PARTS.reduce((sum, part) => sum + plannedTime(part.steps), 0);
  function gauge() {
    $('run-gauge').hidden = TOTAL === 0;
    const spent = PARTS.reduce((sum, part, i) => {
      const { step, left: stored, endsAt, prep } = at(i);
      const now = part.steps[step];
      const remaining = endsAt ? Math.max(0, Math.ceil((endsAt - Date.now()) / 1000)) : stored;
      return sum + plannedTime(part.steps.slice(0, step)) + (now?.seconds && !prep && remaining !== null ? Math.min(now.seconds, Math.max(0, (now.max ?? now.seconds) - remaining)) : 0);
    }, 0);
    $('run-progress').value = TOTAL ? spent / TOTAL : 0;
    $('run-elapsed').textContent = `${clock(spent)}/${clock(TOTAL)}`;
    // Now plus what is left: running late pushes it back, a skipped set brings it forward.
    const end = new Date(Date.now() + (TOTAL - spent) * 1000);
    $('run-expected').textContent = L.lFinish.replace('{0}', end.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' }));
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
    let step = 0, n = 0;
    PARTS.forEach((part, i) => part.steps.forEach((s, index) => {
      // The rests between parts are the page's alone: the server does not count them.
      if (s.between) return;
      if (s.kind !== 'rest' && index < at(i).step && !at(i).skipped[index]) {
        formData.append(`results[${n}].Step`, step);
        formData.append(`results[${n}].Reps`, repsOf(index, i) ?? '');
        formData.append(`results[${n}].Load`, loadOf(index, i) ?? '');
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
    render();
    try { localStorage.removeItem(KEY); } catch { /* nothing was kept */ }
    location.assign(destination);
  });
  $('run-plan').hidden = true;
  root.hidden = false;
  setInterval(tick, 100);
  render();
})();
