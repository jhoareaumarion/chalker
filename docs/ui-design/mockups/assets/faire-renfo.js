// Mockup of the run mode: each part keeps its own step and timer; leaving a part pauses it.
(() => {
  const KEY = 'mock-faire-renfo-4';
  // load: a number is the planned kg, null is left to the athlete, undefined is bodyweight.
  const set = (name, reps, load, extra = {}) => ({ kind: 'set', name, reps, load, target: '', ...extra });
  const timed = (name, seconds, target) => ({ kind: 'timed', name, target, seconds });
  const rest = { kind: 'rest', name: 'Repos', target: '', seconds: 90 };
  const superset = (...exercises) => [1, 2, 3, 4].flatMap((round) =>
    [...exercises, ...(round < 4 ? [rest] : [])].map((e) => ({ ...e, round })));
  const PARTS = [
    { short: 'Éch.', title: 'Échauffement', rounds: 0, steps: [
      timed('Rameur', 240, 'Allure tranquille'),
      set('Ring row', 10), set('Push-up', 10), set('DB Row', 10, null, { hint: 'Léger' })] },
    { short: 'A', title: 'Superset A', rounds: 4, steps: superset(
      set('DB Row', 12, null, { hint: '1 à 3 reps en réserve' }), set('Bench press', 12, 55)) },
    { short: 'B', title: 'Superset B', rounds: 4, steps: superset(
      set('Strict press', 12, 30), timed('Hollow hold', 30, '30 s')) },
    { short: 'C', title: 'Superset C', rounds: 4, steps: superset(
      set('Bicep curl', 12, null), set('DB Bench press', 12, null)) },
  ];

  // Planned length, as the proposal estimates it: 45 s a set, the rests, a minute to set up, 10 min of warm-up.
  const cost = (part, index) => {
    const step = part.steps[index];
    if (!part.rounds) return step.kind === 'set' ? 120 : step.seconds;
    return (index === 0 ? 60 : 0) + (step.kind === 'set' ? 45 : step.seconds);
  };
  const PLANNED = PARTS.reduce((total, part) => total + part.steps.reduce((sum, _, index) => sum + cost(part, index), 0), 0);
  const fresh = () => ({ part: 0, screen: 'start', started: null, parts: PARTS.map(() => ({ step: 0, left: null, endsAt: null, paused: false, reps: {}, loads: {}, skipped: {} })), sync: null });
  let state = fresh();
  try { state = JSON.parse(localStorage.getItem(KEY)) || state; } catch { /* a mockup: start again */ }

  const $ = (id) => document.getElementById(id);
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* not kept */ } };
  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const at = (i = state.part) => state.parts[i];
  const stepOf = (i = state.part) => PARTS[i].steps[at(i).step];
  const done = (i) => at(i).step >= PARTS[i].steps.length;
  // Time is read from the clock, not counted, so a locked screen loses nothing.
  const left = () => at().paused || !at().endsAt ? at().left : Math.max(0, Math.ceil((at().endsAt - Date.now()) / 1000));

  const run = (seconds) => Object.assign(at(), { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  // The get-ready countdown before an effort.
  const prepare = () => { at().prep = true; run(Beeps.countdown()); };
  const effort = () => { at().prep = false; run(stepOf().seconds); };
  const pause = () => { if (at().endsAt) Object.assign(at(), { left: left(), endsAt: null, paused: true }); };
  const clear = () => Object.assign(at(), { left: null, endsAt: null, paused: false, prep: false });
  // A rest starts by itself; an effort waits for the athlete.
  const enter = () => { clear(); if (!done(state.part) && stepOf().kind === 'rest') run(stepOf().seconds); };
  const go = (i) => { pause(); state.part = i; state.screen = 'run'; };
  const advance = () => { at().step += 1; enter(); };

  // What was done, the plan's reps until corrected with − and +.
  const repsOf = (index, i = state.part) => at(i).reps[index] ?? PARTS[i].steps[index].reps;
  const correct = (index, by) => { at().reps[index] = Math.max(0, repsOf(index) + by); };
  // A changed load holds for the later sets of the same movement.
  function loadOf(index, i = state.part) {
    const steps = PARTS[i].steps;
    for (let j = index; j >= 0; j -= 1) {
      if (steps[j].name === steps[index].name && at(i).loads[j] !== undefined) return at(i).loads[j];
    }
    return steps[index].load;
  }
  const weigh = (index, by) => { const now = loadOf(index); at().loads[index] = now === null ? 12.5 : Math.max(0, now + by); };
  const kg = (load) => `${String(load).replace('.', ',')} kg`;
  const describe = (name, reps, load) => [name, reps && `${reps} reps`, typeof load === 'number' && kg(load)].filter(Boolean).join(' · ');
  const skipped = (index, i = state.part) => !!at(i).skipped[index];
  const skips = (i) => Object.keys(at(i).skipped).length;
  // Changed from the plan: a skipped set, other reps, or another load than a planned one.
  const changed = (i) => skips(i) > 0 || PARTS[i].steps.some((step, index) => step.kind === 'set'
    && (repsOf(index, i) !== step.reps || (typeof step.load === 'number' && loadOf(index, i) !== step.load)));
  // The set to do now; during a rest and at the end of a part, the sets of the round just done.
  function correctable() {
    const steps = PARTS[state.part].steps, now = at().step;
    if (steps[now]?.kind === 'set') return [now];
    if (steps[now] && steps[now].kind !== 'rest') return [];
    const found = [];
    for (let i = now - 1; i >= 0 && steps[i].kind === 'set'; i -= 1) found.unshift(i);
    return found.filter((index) => !skipped(index));
  }

  const actions = {
    less(part, index) { correct(index, -1); },
    plus(part, index) { correct(index, 1); },
    lighter(part, index) { weigh(index, -2.5); },
    heavier(part, index) { weigh(index, 2.5); },
    begin() { state.started ??= Date.now(); const i = PARTS.findIndex((_, n) => !done(n)); if (i < 0) state.screen = 'end'; else go(i); },
    open(i) { state.started ??= Date.now(); go(i); },
    home() { pause(); state.screen = 'start'; },
    next() { if (state.part < PARTS.length - 1) go(state.part + 1); else { pause(); state.screen = 'end'; } },
    pause() { if (at().paused) run(at().left); else pause(); },
    more() { if (at().prep) return;
      const s = left() + 15; if (at().paused) at().left = s; else run(s); },
    undo() { if (at().step > 0) { at().step -= 1; delete at().skipped[at().step]; enter(); pause(); } },
    skip() { at().skipped[at().step] = true; advance(); },
    main() {
      if (done(state.part)) return actions.next();
      const step = stepOf();
      if (at().paused) return run(at().left);
      if (at().prep) { Beeps.go(); return effort(); }
      if (step.kind === 'timed' && at().left === null) return prepare();
      advance();
    },
    // Offline, a validated session waits on the phone; once sent, the server notifies.
    validate() { state.sync = $('offline').checked ? 'waiting' : 'done'; },
    online() { state.sync = 'synced'; $('offline').checked = false; },
    reset() { state = fresh(); },
  };

  const status = (i) => `${done(i) ? 'Terminée' : at(i).step ? 'Commencée' : 'À faire'}${changed(i) ? ' · ajustée' : ''}`;

  function list(node, label, details = () => []) {
    node.replaceChildren(...PARTS.map((part, i) => {
      const item = document.createElement('li');
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn';
      button.dataset.do = 'open';
      button.dataset.part = i;
      button.append(Object.assign(document.createElement('strong'), { textContent: part.title }), Object.assign(document.createElement('span'), { textContent: label(i) }));
      item.append(button, ...details(i).map((text) => Object.assign(document.createElement('p'), { className: 'muted', textContent: text })));
      return item;
    }));
  }

  function render() {
    for (const id of ['start', 'run', 'end']) $(id).hidden = state.screen !== id;
    if (state.screen === 'start') {
      list($('overview'), status);
      $('begin').textContent = state.started ? 'Reprendre' : 'Commencer';
    }
    if (state.screen === 'end') list($('summary'), status, (i) => {
      const lines = {};
      let missing = 0;
      PARTS[i].steps.forEach((step, index) => {
        if (step.kind === 'rest') return;
        if (index >= at(i).step) { missing += 1; return; }
        const load = loadOf(index, i);
        const what = skipped(index, i) ? 'passée' : step.kind === 'timed' ? 'faite'
          : typeof load === 'number' ? `${repsOf(index, i)} × ${kg(load)}` : repsOf(index, i);
        (lines[step.name] ??= []).push(what);
      });
      const shown = Object.entries(lines).map(([name, reps]) => `${name} : ${reps.join(' · ')}`);
      return missing ? [...shown, `${missing} série${missing > 1 ? 's' : ''} non faite${missing > 1 ? 's' : ''}`] : shown;
    });
    if (state.screen === 'end') renderSync();
    if (state.screen === 'run') renderRun();
    tick();
  }

  function repRow(index) {
    const step = PARTS[state.part].steps[index];
    const row = Object.assign(document.createElement('div'), { className: 'run-set' });
    const stepper = (value, unit, differs, down, up, what) => {
      const box = Object.assign(document.createElement('div'), { className: differs ? 'run-stepper changed' : 'run-stepper' });
      const button = (action, text, label) => {
        const b = Object.assign(document.createElement('button'), { type: 'button', className: 'btn', textContent: text });
        Object.assign(b.dataset, { do: action, index });
        b.setAttribute('aria-label', `${label}, ${step.name}`);
        return b;
      };
      const shown = document.createElement('p');
      shown.append(Object.assign(document.createElement('strong'), { textContent: value }), Object.assign(document.createElement('span'), { textContent: unit }));
      box.append(button(down, '−', `Moins de ${what}`), shown, button(up, '+', `Plus de ${what}`));
      return box;
    };
    // Named when it is not the movement shown above it.
    if (index !== at().step) row.append(Object.assign(document.createElement('p'), { className: 'muted', textContent: step.name }));
    row.append(stepper(repsOf(index), 'reps', repsOf(index) !== step.reps, 'less', 'plus', 'reps'));
    const load = loadOf(index);
    if (load !== undefined) {
      row.append(stepper(load === null ? '–' : String(load).replace('.', ','), 'kg', typeof step.load === 'number' && load !== step.load, 'lighter', 'heavier', 'charge'));
    }
    return row;
  }

  // The part after the current one that is still to do.
  const upcoming = () => PARTS.findIndex((_, i) => i > state.part && !done(i));

  function renderSteps() {
    const next = upcoming();
    $('steps').replaceChildren(...PARTS.map((p, i) => {
      const item = document.createElement('li');
      const current = i === state.part;
      const kind = current ? 'current' : done(i) ? 'done' : i === next ? 'next' : at(i).step ? 'started' : 'todo';
      const button = Object.assign(document.createElement('button'), { type: 'button', className: `run-step ${kind}${changed(i) ? ' changed' : ''}` });
      Object.assign(button.dataset, { do: 'open', part: i });
      const mark = `${done(i) ? '✓' : ''}${changed(i) ? '±' : ''}`;
      button.append(Object.assign(document.createElement('strong'), { textContent: p.short }),
        Object.assign(document.createElement('span'), { textContent: mark || (current ? 'en cours' : kind === 'next' ? 'ensuite' : kind === 'started' ? 'à finir' : '\u00a0') }));
      const spoken = current ? 'en cours' : kind === 'next' ? 'la suivante' : '';
      button.setAttribute('aria-label', [p.title, spoken, status(i)].filter(Boolean).join(', '));
      if (current) button.setAttribute('aria-current', 'step');
      item.append(button);
      return item;
    }));
    $('steps').querySelector('[aria-current]').scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }

  function renderSync() {
    $('validate').hidden = !!state.sync;
    $('waiting').hidden = state.sync !== 'waiting';
    $('sent').hidden = !['done', 'synced'].includes(state.sync);
    $('notification').hidden = state.sync !== 'synced';
  }

  function renderRun() {
    const part = PARTS[state.part], over = done(state.part), step = stepOf(), paused = at().paused;
    renderSteps();
    $('title').textContent = part.title;
    $('round').hidden = !part.rounds || over;
    $('round').textContent = over ? '' : `Tour ${step.round} / ${part.rounds}`;

    const last = state.part === PARTS.length - 1;
    $('phase').textContent = over ? 'Bravo' : paused ? 'En pause' : at().prep ? 'Prêt ?' : step.kind === 'rest' ? 'Récupère' : 'À toi';
    $('name').textContent = over ? `${part.title} terminé` : step.name;
    $('target').textContent = over ? '' : step.target;
    $('target').hidden = step?.kind === 'set';
    $('hint').textContent = over ? '' : step.hint || '';
    $('reps').replaceChildren(...correctable().map(repRow));
    // The step that really comes next, rests included, shown as a ghost of the card.
    const afterAt = at().step + 1, after = over ? null : part.steps[afterAt];
    $('next').hidden = over;
    $('next-name').textContent = !after ? `Fin : ${part.title}` : after.name;
    $('next-detail').textContent = !after ? (last ? 'Puis le récapitulatif' : `Puis ${PARTS[state.part + 1].title}`)
      : after.kind === 'rest' ? clock(after.seconds)
      : after.kind === 'set' ? describe('', repsOf(afterAt), loadOf(afterAt)) : after.target;
    $('main').textContent = over ? (last ? 'Voir le récapitulatif' : `Passer à : ${PARTS[state.part + 1].title}`)
      : paused ? 'Reprendre'
      : step.kind === 'rest' ? 'Continuer'
      : step.kind === 'timed' && at().left === null ? 'Lancer le chrono'
      : at().prep ? 'Partir maintenant'
      : step.kind === 'timed' ? 'J’ai fini'
      : 'Série faite';
    $('pause').hidden = over || !at().endsAt;
    $('more').hidden = over || step.kind !== 'rest';
    $('card').classList.toggle('run-prep', !!at().prep);
    $('undo').disabled = at().step === 0;
    $('skip').hidden = over || step.kind === 'rest';
  }

  let heard = '';
  // One beep for each second: a double one at 10 s, then the countdown.
  function beep(seconds, duration) {
    const now = `${state.part}:${at().step}:${at().prep}:${seconds}`;
    if (at().paused || !at().endsAt || now === heard) return;
    heard = now;
    if (seconds > 0 && seconds <= Beeps.countdown()) Beeps.count();
    else if (seconds === 10 && duration > 10) Beeps.warn();
  }

  // The high beep starts what comes next.
  function finish() {
    navigator.vibrate?.([200, 100, 200]);
    Beeps.go();
    if (at().prep) return effort();
    const rested = stepOf().kind === 'rest';
    advance();
    // The countdown of the rest has already announced the effort that follows it.
    if (rested && !done(state.part) && stepOf().kind === 'timed') effort();
  }

  function tick() {
    // The gauge counts planned time: that of every set validated or skipped, plus what a running timer has used.
    const spent = PARTS.reduce((total, part, i) => {
      const { step, left: stored, endsAt, prep } = at(i);
      const passed = part.steps.slice(0, step).reduce((sum, _, index) => sum + cost(part, index), 0);
      const now = part.steps[step];
      const remaining = endsAt ? Math.max(0, Math.ceil((endsAt - Date.now()) / 1000)) : stored;
      return total + passed + (now?.seconds && !prep && remaining !== null ? now.seconds - remaining : 0);
    }, 0);
    $('gauge').value = spent / PLANNED;
    $('elapsed').textContent = `${clock(spent)}/${clock(PLANNED)}`;
    // The end as a time of day: now, plus the planned time left. Running late pushes it back, a skipped set brings it forward.
    const end = new Date(Date.now() + (PLANNED - spent) * 1000);
    $('finish').textContent = `Fin prévue à ${end.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })}`;
    if (state.screen !== 'run') return;
    const step = done(state.part) ? null : stepOf();
    $('timer').hidden = !step?.seconds;
    if (!step?.seconds) return;
    const seconds = left() ?? step.seconds;
    $('timer').textContent = at().prep ? seconds : clock(seconds);
    beep(seconds, step.seconds);
    if (seconds === 0) {
      finish();
      save();
      render();
    }
  }

  document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    actions[button.dataset.do](Number(button.dataset.part), Number(button.dataset.index));
    save();
    render();
  });
  setInterval(tick, 100);
  render();
})();
