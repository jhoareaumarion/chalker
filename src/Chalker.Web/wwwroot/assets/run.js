// The run of a planned session (ADR 0032): one step at a time, from the steps the server rendered. Progress is kept on
// the phone and nothing is sent here. The script holds no text: the page sends it written.
(() => {
  const root = document.getElementById('run');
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
  const fresh = () => ({ part: 0, screen: 'start', started: null, parts: PARTS.map(() => ({ step: 0, left: null, endsAt: null, paused: false, skipped: {} })) });
  let state = fresh();
  try {
    const kept = JSON.parse(localStorage.getItem(KEY));
    if (kept?.parts.length === PARTS.length) state = kept;
  } catch { /* nothing kept, or unreadable: start again */ }
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* the run goes on, unsaved */ } };

  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const decimal = (value) => String(value).replace('.', ',');
  const at = (i = state.part) => state.parts[i];
  const stepOf = (i = state.part) => PARTS[i].steps[at(i).step];
  const done = (i) => at(i).step >= PARTS[i].steps.length;
  const skips = (i) => Object.keys(at(i).skipped).length;
  const changed = (i) => skips(i) > 0;
  const target = (step) => [step.reps && `${step.reps} ${L.lReps}`, step.load !== null && `${decimal(step.load)} kg`,
    step.seconds && clock(step.seconds), step.kind !== 'free' && step.detail].filter(Boolean).join(' · ');

  // Time is read from the clock, not counted, so a locked screen loses nothing.
  const left = () => (at().paused || !at().endsAt ? at().left : Math.max(0, Math.ceil((at().endsAt - Date.now()) / 1000)));
  const run = (seconds) => Object.assign(at(), { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  const pause = () => { if (at().endsAt) Object.assign(at(), { left: left(), endsAt: null, paused: true }); };
  const clear = () => Object.assign(at(), { left: null, endsAt: null, paused: false });
  // A rest starts by itself; an effort waits for the athlete.
  const enter = () => { clear(); if (!done(state.part) && stepOf().kind === 'rest') run(stepOf().seconds); };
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
    main() {
      if (done(state.part)) {
        if (state.part < PARTS.length - 1) go(state.part + 1);
        else state.screen = 'end';
        return;
      }
      const step = stepOf();
      if (at().paused) run(at().left);
      else if (step.kind === 'timed' && at().left === null) run(step.seconds);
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
      const what = at(i).skipped[index] ? L.lSkipped : target(step) || L.lDoneOne;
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

  function renderStep() {
    const part = PARTS[state.part], over = done(state.part), step = stepOf(), paused = at().paused;
    renderParts();
    $('run-title').textContent = part.title;
    $('run-round').hidden = over || !step.rounds;
    $('run-round').textContent = over || !step.rounds ? '' : `${L.lRound} ${step.round} / ${step.rounds}`;
    $('run-phase').textContent = over ? L.lBravo : paused ? L.lPaused : step.kind === 'rest' ? L.lRest : L.lGo;
    $('run-name').textContent = over ? `${part.title} ${L.lPartDone}` : step.name;
    $('run-target').textContent = over ? '' : step.kind === 'free' ? step.detail : step.kind === 'rest' ? '' : target(step);
    $('run-target').classList.toggle('prewrap', step?.kind === 'free');

    // The step that really comes next, rests included, shown as a ghost of the card.
    const after = over ? null : part.steps[at().step + 1], last = state.part === PARTS.length - 1;
    $('run-next').hidden = over;
    $('run-next-name').textContent = after ? after.name : `${L.lEnd} ${part.title}`;
    $('run-next-detail').textContent = after
      ? (after.kind === 'rest' ? clock(after.seconds) : target(after))
      : last ? L.lThenRecap : `${L.lThen} ${PARTS[state.part + 1].title}`;

    $('run-main').textContent = over ? (last ? L.lRecap : `${L.lGoTo} ${PARTS[state.part + 1].title}`)
      : paused ? L.lResume
      : step.kind === 'rest' ? L.lContinue
      : step.kind === 'timed' ? (at().left === null ? L.lStart : L.lFinished)
      : L.lSetDone;
    $('run-pause').hidden = over || !at().endsAt;
    $('run-more').hidden = over || step.kind !== 'rest';
    $('run-skip').hidden = over || step.kind === 'rest';
    $('run-undo').disabled = at().step === 0;
  }

  function render() {
    for (const screen of ['start', 'step', 'end']) $(`run-${screen}`).hidden = state.screen !== screen;
    if (state.screen === 'start') {
      list($('run-overview'));
      $('run-begin').textContent = state.started ? L.lAgain : L.lBegin;
    }
    if (state.screen === 'end') list($('run-summary'), recap);
    if (state.screen === 'step') renderStep();
    tick();
  }

  function tick() {
    if (state.screen !== 'step') return;
    const step = done(state.part) ? null : stepOf();
    $('run-timer').hidden = !step?.seconds;
    if (!step?.seconds) return;
    const seconds = left() ?? step.seconds;
    $('run-timer').textContent = clock(seconds);
    if (seconds === 0) {
      navigator.vibrate?.([200, 100, 200]);
      advance();
      save();
      render();
    }
  }

  // The screen stays on while the run is open, where the browser allows it.
  const awake = () => { if (document.visibilityState === 'visible') navigator.wakeLock?.request('screen').catch(() => {}); };
  document.addEventListener('visibilitychange', awake);
  awake();

  root.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    actions[button.dataset.do](Number(button.dataset.part));
    save();
    render();
  });
  $('run-plan').hidden = true;
  root.hidden = false;
  setInterval(tick, 100);
  render();
})();
