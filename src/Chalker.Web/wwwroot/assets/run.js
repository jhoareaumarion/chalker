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
    steps: [...part.querySelectorAll('[data-step]')].map((step) => {
      const d = step.dataset;
      return { kind: d.kind, name: d.name, detail: d.detail, reps: number(d.reps), load: number(d.load), loadable: d.loadable === 'true',
        seconds: number(d.seconds), cost: Number(d.cost), round: Number(d.round), rounds: number(d.rounds) };
    }),
  }));

  const KEY = `chalker-run:${L.key}`;
  const fresh = () => ({ part: 0, screen: 'start', started: null, parts: PARTS.map(() => ({ step: 0, left: null, endsAt: null, paused: false, skipped: {}, reps: {}, loads: {} })) });
  let state = fresh();
  try {
    const kept = JSON.parse(localStorage.getItem(KEY));
    if (kept?.parts.length === PARTS.length) state = kept;
  } catch { /* nothing kept, or unreadable: start again */ }
  // A refused validation says why on the first screen.
  if (L.lProblem) state.screen = 'start';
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
  const target = (step, reps = step.reps, load = step.load) => [reps && `${reps} ${L.lReps}`, load !== null && `${decimal(load)} kg`,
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
  const effort = () => { at().prep = false; run(stepOf().seconds); };
  // A rest starts by itself; an effort waits for the athlete.
  const enter = () => { clear(); if (!done(state.part) && stepOf().kind === 'rest' && stepOf().seconds) run(stepOf().seconds); };
  const go = (i) => { pause(); state.part = i; state.screen = 'step'; };
  const advance = () => { at().step += 1; enter(); };

  const actions = {
    begin() {
      state.started ??= Date.now();
      const i = PARTS.findIndex((_, n) => !done(n));
      if (i < 0) state.screen = 'end'; else go(i);
    },
    open(i) { state.started ??= Date.now(); go(i); },
    home() { pause(); state.screen = 'start'; },
    pause() { if (at().paused) run(at().left); else pause(); },
    more() { const seconds = left() + 15; if (at().paused) at().left = seconds; else run(seconds); },
    undo() {
      if (at().step === 0) return;
      at().step -= 1;
      delete at().skipped[at().step];
      enter();
      pause();
    },
    skip() { at().skipped[at().step] = true; advance(); },
    less(part, index) { (at().reps ??= {})[index] = Math.max(0, repsOf(index) - 1); },
    plus(part, index) { (at().reps ??= {})[index] = repsOf(index) + 1; },
    // The first press on a load the plan did not give proposes 12,5 kg.
    lighter(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? 12.5 : Math.max(0, loadOf(index) - 2.5); },
    heavier(part, index) { (at().loads ??= {})[index] = loadOf(index) === null ? 12.5 : loadOf(index) + 2.5; },
    main() {
      if (done(state.part)) {
        if (state.part < PARTS.length - 1) go(state.part + 1);
        else state.screen = 'end';
        return;
      }
      const step = stepOf();
      if (at().paused) run(at().left);
      else if (at().prep) { beeps.go(); effort(); }
      else if (step.kind === 'timed' && at().left === null) prepare();
      else advance();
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

  // The set to do now; during a rest and at the end of a part, the sets of the round just done.
  function correctable() {
    const steps = PARTS[state.part].steps, now = at().step;
    const counts = (index) => steps[index].reps !== null || steps[index].loadable;
    if (steps[now] && steps[now].kind !== 'rest') return counts(now) ? [now] : [];
    const found = [];
    for (let i = now - 1; i >= 0 && steps[i].kind !== 'rest'; i -= 1) {
      if (!at().skipped[i] && counts(i)) found.unshift(i);
    }
    return found;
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
    // Named when it is not the movement shown above it.
    if (index !== at().step) row.append(element('p', { className: 'muted', textContent: step.name }));
    if (step.reps !== null) row.append(stepper(index, repsOf(index), L.lReps, repsOf(index) !== step.reps, 'less', 'plus'));
    if (step.loadable) {
      const load = loadOf(index);
      row.append(stepper(index, load === null ? '–' : decimal(load), 'kg', load !== step.load, 'lighter', 'heavier'));
    }
    return row;
  }

  function renderStep() {
    const part = PARTS[state.part], over = done(state.part), step = stepOf(), paused = at().paused;
    renderParts();
    $('run-title').textContent = part.title;
    $('run-round').hidden = over || !step.rounds;
    $('run-round').textContent = over || !step.rounds ? '' : `${L.lRound} ${step.round} / ${step.rounds}`;
    $('run-phase').textContent = over ? L.lBravo : paused ? L.lPaused : at().prep ? L.lReady : step.kind === 'rest' ? L.lRest : L.lGo;
    $('run-name').textContent = over ? `${part.title} ${L.lPartDone}` : step.name;
    $('run-target').textContent = over ? '' : step.kind === 'free' ? step.detail : step.kind === 'rest' ? '' : step.detail;
    $('run-sets').replaceChildren(...correctable().map(setRow));
    $('run-target').classList.toggle('prewrap', step?.kind === 'free');

    // The step that really comes next, rests included, shown as a ghost of the card.
    const after = over ? null : part.steps[at().step + 1], last = state.part === PARTS.length - 1;
    $('run-next').hidden = over;
    $('run-next-name').textContent = after ? after.name : `${L.lEnd} ${part.title}`;
    $('run-next-detail').textContent = after
      ? (after.kind === 'rest' ? (after.seconds ? clock(after.seconds) : '') : planned(at().step + 1))
      : last ? L.lThenRecap : `${L.lThen} ${PARTS[state.part + 1].title}`;

    $('run-main').textContent = over ? (last ? L.lRecap : `${L.lGoTo} ${PARTS[state.part + 1].title}`)
      : paused ? L.lResume
      : at().prep ? L.lNow
      : step.kind === 'rest' ? L.lContinue
      : step.kind === 'timed' ? (at().left === null ? L.lStart : L.lFinished)
      : L.lSetDone;
    $('run-pause').hidden = over || !at().endsAt;
    $('run-more').hidden = over || step.kind !== 'rest' || !step.seconds;
    $('run-skip').hidden = over || step.kind === 'rest';
    $('run-undo').disabled = at().step === 0;
  }

  function render() {
    for (const screen of ['start', 'step', 'end']) $(`run-${screen}`).hidden = state.screen !== screen;
    if (state.screen === 'start') {
      list($('run-overview'));
      $('run-problem').hidden = !L.lProblem;
      $('run-problem').firstElementChild.textContent = L.lProblem ?? '';
      $('run-begin').textContent = state.started ? L.lAgain : L.lBegin;
    }
    if (state.screen === 'end') list($('run-summary'), recap);
    if (state.screen === 'step') renderStep();
    tick();
  }

  // One beep for each second: a double one at ten seconds, then the countdown.
  let heard = '';
  function beep(seconds, duration) {
    const now = `${state.part}:${at().step}:${at().prep}:${seconds}`;
    if (at().paused || !at().endsAt || now === heard) return;
    heard = now;
    if (seconds > 0 && seconds <= countdown) beeps.count();
    else if (seconds === 10 && duration > 10) beeps.warn();
  }

  // A timer has run out: the high beep starts what comes next.
  function finish() {
    navigator.vibrate?.([200, 100, 200]);
    beeps.go();
    if (at().prep) return effort();
    const rested = stepOf().kind === 'rest';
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
      return sum + plannedTime(part.steps.slice(0, step)) + (now?.seconds && !prep && remaining !== null ? Math.max(0, now.seconds - remaining) : 0);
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
    const step = done(state.part) ? null : stepOf();
    $('run-timer').hidden = !step?.seconds;
    if (!step?.seconds) return;
    const seconds = left() ?? step.seconds;
    $('run-timer').textContent = at().prep ? seconds : clock(seconds);
    beep(seconds, step.seconds);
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
      if (s.kind !== 'rest' && index < at(i).step && !at(i).skipped[index]) {
        formData.append(`results[${n}].Step`, step);
        formData.append(`results[${n}].Reps`, repsOf(index, i) ?? '');
        formData.append(`results[${n}].Load`, loadOf(index, i) ?? '');
        n += 1;
      }
      step += 1;
    }));
  });

  root.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    actions[button.dataset.do](Number(button.dataset.part), Number(button.dataset.index));
    save();
    render();
  });
  $('run-plan').hidden = true;
  root.hidden = false;
  setInterval(tick, 100);
  render();
})();
