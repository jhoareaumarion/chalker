// Mockup of scaling a movement up or down while running a planned Renfo (#305), on the run screen of the app.
// Script only switches states; nothing here is the application.
(() => {
  const KEY = 'mock-renfo-run-scale-3';
  // The ladders of #305, easier first. In the product they come from seed/movements.json.
  const LADDERS = [
    ['Knee push-up', 'Push-up', 'Pike push-up', 'Box pike push-up', 'Kipping handstand push-up', 'Strict handstand push-up', 'Deficit handstand push-up'],
    ['Ring row', 'Box pull-up', 'Single-leg box pull-up', 'Pull-up', 'Strict pull-up'],
    ['Box chest-to-bar pull-up', 'Single-leg box chest-to-bar pull-up', 'Chest-to-bar pull-up', 'Strict chest-to-bar pull-up'],
    ['Box knee raise', 'Hanging knee raise', 'Knees-to-elbows', 'Toes-to-bar'],
    ['Box muscle-up', 'Single-leg box muscle-up', 'Bar muscle-up'],
    ['Toe-assisted ring muscle-up', 'Ring muscle-up', 'Strict ring muscle-up'],
    ['Box dip', 'Negative bar dip', 'Bar dip', 'Negative ring dip', 'Ring dip'],
    ['Air squat', 'Box pistol squat', 'Assisted pistol squat', 'Pistol squat'],
    ['Box step-up', 'Box jump', 'Box jump over'],
    ['Single under', 'Double under', 'Triple-under'],
    ['Lying-to-standing rope climb', 'Rope climb', 'Legless rope climb'],
  ];
  // The athlete's default box height (Profil, Standards par défaut, #98).
  const BOX_CM = 60;
  const ladderOf = (name) => LADDERS.find((l) => l.includes(name)) ?? null;
  const usesBox = (name) => /(^|\s)box\s/i.test(name);

  const set = (name, round, extra) => ({ kind: 'set', name, round, ...extra });
  const rest = (seconds, round) => ({ kind: 'rest', seconds, round });
  const sets = (count, name, extra, seconds) => Array.from({ length: count }, (_, n) => [set(name, n + 1, extra), ...(n < count - 1 ? [rest(seconds, n + 1)] : [])]).flat();
  const plan = () => [
    { short: 'A', title: 'Renfo A', skillset: 'pushing', steps: sets(3, 'Push-up', { reps: 12 }, 90) },
    { short: 'B', title: 'Renfo B', skillset: 'legs', steps: sets(3, 'Air squat', { reps: 15 }, 60) },
    { short: 'C', title: 'Renfo C', skillset: 'core', steps: sets(3, 'Plank', { hold: 30 }, 60) },
  ];
  const fresh = () => ({ screen: 'start', part: 0, sync: null, started: null, history: [],
    parts: plan().map((p) => ({ ...p, at: 0, left: null, endsAt: null, paused: false, timing: false })) });
  let state = fresh();
  try { state = JSON.parse(localStorage.getItem(KEY)) || state; } catch { /* a mockup: start again */ }

  const $ = (id) => document.getElementById(id);
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* not kept */ } };
  const el = (tag, props = {}, ...children) => { const n = Object.assign(document.createElement(tag), props); n.append(...children); return n; };
  const svgEl = (tag, attributes) => { const n = document.createElementNS('http://www.w3.org/2000/svg', tag); for (const [k, v] of Object.entries(attributes)) n.setAttribute(k, v); return n; };
  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const part = (i = state.part) => state.parts[i];
  const step = (p = part()) => p.steps[p.at];
  const finished = (p) => p.at >= p.steps.length;
  const nextPart = () => state.parts.findIndex((p, n) => n > state.part && !finished(p));
  const status = (p) => finished(p) ? 'Terminée' : p.at ? 'à finir' : 'À faire';

  // The movement a set is done with: the planned one, moved along its ladder by the athlete's taps.
  const done = (s) => { const l = ladderOf(s.name); return l ? l[l.indexOf(s.name) + (s.shift ?? 0)] : s.name; };
  const neighbour = (s, by) => { const l = ladderOf(s.name); return l ? l[l.indexOf(s.name) + (s.shift ?? 0) + by] ?? null : null; };
  const amount = (s) => s.hold ? clock(s.hold) : `${s.reps} reps`;
  const detail = (s, name = done(s)) => [amount(s), usesBox(name) ? `Box ${BOX_CM} cm` : null].filter(Boolean).join(' · ');
  const changed = (p) => p.steps.some((s) => s.shift);

  // Time is read from the clock, not counted, so a locked screen loses nothing.
  const left = (p = part()) => p.paused || !p.endsAt ? p.left : Math.max(0, Math.ceil((p.endsAt - Date.now()) / 1000));
  const run = (seconds, p = part()) => Object.assign(p, { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  const pause = (p = part()) => { if (p.endsAt) Object.assign(p, { left: left(p), endsAt: null, paused: true }); };
  const enter = (p = part()) => {
    Object.assign(p, { left: null, endsAt: null, paused: false, timing: false });
    if (!finished(p) && step(p).kind === 'rest') run(step(p).seconds, p);
    if (finished(p) && nextPart() >= 0) run(180, p);
  };
  const advance = (p = part()) => { p.at += 1; enter(p); };
  const go = (i) => { pause(); state.part = i; state.screen = 'run'; if (!part().at) enter(); };

  const actions = {
    begin() { state.started ??= Date.now(); const i = state.parts.findIndex((p) => !finished(p)); if (i < 0) state.screen = 'end'; else go(i); },
    open(i) { state.started ??= Date.now(); go(i); },
    home() { pause(); state.screen = 'start'; },
    pause() { const p = part(); if (p.paused) run(p.left); else pause(); },
    more() { const p = part(); const s = left() + 15; if (p.paused) p.left = s; else run(s); },
    undo() { const back = state.history.pop(); if (back) state.parts[state.part] = JSON.parse(back); },
    skip() { const p = part(); step(p).skipped = true; advance(p); },
    less(_, i) { const s = part().steps[i]; s.reps = Math.max(0, s.reps - 1); s.adjusted = true; },
    plus(_, i) { const s = part().steps[i]; s.reps += 1; s.adjusted = true; },
    easier() { const s = step(); if (neighbour(s, -1)) s.shift = (s.shift ?? 0) - 1; },
    harder() { const s = step(); if (neighbour(s, 1)) s.shift = (s.shift ?? 0) + 1; },
    back() { step().shift = 0; },
    main() {
      const p = part();
      if (finished(p)) { const n = nextPart(); if (n >= 0) go(n); else { pause(); state.screen = 'end'; } return; }
      const s = step(p);
      if (s.kind === 'rest') return advance(p);
      if (s.hold && !p.timing) { p.timing = true; run(s.hold, p); return; }
      advance(p);
    },
    validate() { state.sync = $('offline').checked ? 'waiting' : 'done'; },
    reset() { state = fresh(); },
  };
  const KEPT = ['main', 'skip', 'easier', 'harder', 'back'];

  function list(node, details) {
    node.replaceChildren(...state.parts.map((p, i) => {
      const button = el('button', { type: 'button', className: 'btn run-part-row' }, el('strong', { textContent: p.title }), el('span', { textContent: status(p) }));
      Object.assign(button.dataset, { do: 'open', part: i });
      return el('li', {}, button, ...details(p));
    }));
  }

  function renderParts() {
    const next = nextPart();
    $('parts').replaceChildren(...state.parts.map((p, i) => {
      const current = i === state.part;
      const kind = current ? 'current' : finished(p) ? 'done' : i === next ? 'next' : p.at ? 'started' : 'todo';
      const mark = `${finished(p) ? '✓' : ''}${changed(p) ? '±' : ''}`;
      const word = current ? 'en cours' : kind === 'next' ? 'ensuite' : kind === 'started' ? 'à finir' : ' ';
      const button = el('button', { type: 'button', className: `run-part ${kind}${changed(p) ? ' changed' : ''}` }, el('strong', { textContent: p.short }), el('span', { textContent: mark || word }));
      Object.assign(button.dataset, { do: 'open', part: i });
      button.setAttribute('aria-label', `${p.title}, ${status(p)}`);
      if (current) button.setAttribute('aria-current', 'step');
      const item = el('li', {});
      if (i) { const sep = el('span', { className: 'run-sep', textContent: '»' }); sep.setAttribute('aria-hidden', 'true'); item.append(sep); }
      item.append(button);
      return item;
    }));
  }

  // A round as a disc, in the colour of the skillset it works, filled once done (#298).
  function renderRounds(p) {
    const s = step(p) ?? p.steps.at(-1), rounds = Math.max(...p.steps.map((x) => x.round));
    $('round').setAttribute('aria-label', `Tour ${s.round} sur ${rounds}`);
    $('round').replaceChildren(...Array.from({ length: rounds }, (_, r) => {
      const index = p.steps.findIndex((x) => x.kind === 'set' && x.round === r + 1);
      const current = !finished(p) && s.round === r + 1;
      const svg = svgEl('svg', { viewBox: '0 0 40 40', class: current ? 'run-bubble is-current' : 'run-bubble', 'aria-hidden': 'true' });
      const g = svgEl('g', { class: `family-${p.skillset}${index < p.at && !p.steps[index].skipped ? ' is-done' : ''}` });
      g.append(svgEl('circle', { class: 'run-fill', cx: 20, cy: 20, r: 17 }), svgEl('circle', { class: 'run-ring', cx: 20, cy: 20, r: 17 }));
      svg.append(g);
      return svg;
    }));
  }

  function stepper(index, value, unit, differs) {
    const box = el('div', { className: differs ? 'run-stepper changed' : 'run-stepper' });
    const button = (action, text, label) => {
      const b = el('button', { type: 'button', className: 'btn', textContent: text });
      Object.assign(b.dataset, { do: action, index });
      b.setAttribute('aria-label', `${label} ${unit}, ${done(part().steps[index])}`);
      return b;
    };
    box.append(button('less', '−', 'Moins de'), el('p', {}, el('strong', { textContent: value }), el('span', { textContent: unit })), button('plus', '+', 'Plus de'));
    return box;
  }

  function renderRun() {
    const p = part(), over = finished(p), s = over ? null : step(p), following = nextPart();
    const between = over && following >= 0;
    renderParts();
    renderRounds(p);
    $('title').textContent = p.title;
    $('phase').textContent = p.paused ? 'En pause' : over || s.kind === 'rest' ? 'Récupère' : 'À toi';
    const isSet = s?.kind === 'set';
    $('name').textContent = over ? `Fin : ${p.title}` : isSet ? done(s) : 'Repos';
    $('name').hidden = !!s && s.kind === 'rest';
    // Its place on the ladder, and the way back to the planned movement in one tap.
    const ladder = isSet ? ladderOf(s.name) : null;
    $('variant').hidden = !isSet || !s.shift;
    $('position').textContent = isSet && s.shift ? `Variante ${ladder.indexOf(done(s)) + 1} sur ${ladder.length}` : '';
    $('back-text').textContent = isSet && s.shift ? `Revenir à ${s.name}` : '';
    if (isSet && s.shift) $('back').setAttribute('aria-label', `Revenir à ${s.name}`);
    // Under the name, what the steppers do not show: the box height, the hold time before the timer starts.
    $('target').textContent = !isSet ? '' : [s.hold && !p.timing ? clock(s.hold) : null, usesBox(done(s)) ? `Box ${BOX_CM} cm` : null].filter(Boolean).join(' · ');
    $('sets').replaceChildren(...(isSet && !s.hold ? [el('div', { className: 'run-set' }, stepper(p.at, String(s.reps), 'reps', !!s.adjusted))] : []));
    if (between) {
      const n = state.parts[following];
      $('sets').replaceChildren(el('h2', { textContent: `Puis ${n.title}` }), el('ul', { className: 'run-steps-list' }, el('li', { textContent: n.steps[0].name })));
    }

    // Scale down and scale up: only on a set whose movement has a ladder, each only when the ladder goes that way.
    const down = isSet ? neighbour(s, -1) : null, up = isSet ? neighbour(s, 1) : null;
    $('scale').hidden = !down && !up;
    $('easier').hidden = !down;
    $('harder').hidden = !up;
    $('easier-name').textContent = down ?? '';
    $('harder-name').textContent = up ?? '';
    $('easier').setAttribute('aria-label', down ? `Plus facile : ${down}` : 'Plus facile');
    $('harder').setAttribute('aria-label', up ? `Plus dur : ${up}` : 'Plus dur');

    // The next set shows the planned movement again.
    const after = over ? null : p.steps[p.at + 1];
    $('next').hidden = between;
    $('next-name').textContent = after ? (after.kind === 'rest' ? 'Repos' : after.name) : `Fin : ${p.title}`;
    $('next-detail').textContent = after ? (after.kind === 'rest' ? clock(after.seconds) : detail(after, after.name))
      : following >= 0 ? `Puis ${state.parts[following].title}` : 'Puis le récapitulatif';

    const starts = isSet && s.hold && !p.timing;
    $('main').textContent = over ? (between ? 'Passer le repos' : 'Voir le récapitulatif') : s.kind === 'rest' ? 'Passer le repos' : s.hold ? (p.timing ? 'J’ai fini' : 'Lancer le chrono') : 'Série terminée';
    $('main').classList.toggle('btn-primary', !starts);
    $('main').classList.toggle('btn-timer-solid', !!starts);
    const timing = !!p.endsAt || p.paused;
    $('pause').disabled = !timing;
    $('pause').setAttribute('aria-label', p.paused ? 'Reprendre' : 'Pause');
    $('pause').querySelector('use').setAttribute('href', p.paused ? '#i-play' : '#i-pause');
    $('more').disabled = !(s?.kind === 'rest' || between);
    $('skip').disabled = !isSet;
    $('undo').disabled = !state.history.length;
  }

  // What was done in a part, a line a movement; a variant names the set it replaced.
  function recap(p) {
    const lines = new Map();
    let missing = 0;
    p.steps.forEach((s, index) => {
      if (s.kind === 'rest') return;
      if (index >= p.at) { missing += 1; return; }
      const name = s.skipped ? s.name : done(s);
      const text = s.skipped ? 'passée' : amount(s) + (usesBox(name) ? ` · Box ${BOX_CM} cm` : '');
      if (!lines.has(name)) lines.set(name, { sets: [], variant: name !== s.name ? s.name : null, rounds: [] });
      const line = lines.get(name);
      line.sets.push(text);
      line.rounds.push(s.round);
    });
    const shown = [...lines].map(([name, line]) => {
      const item = el('li', {}, `${name} : ${line.sets.join(', ')}`);
      if (line.variant) item.append(' ', el('span', { className: 'tag tag-variant', textContent: `au lieu de ${line.variant}, tour ${line.rounds.join(' et ')}` }));
      return item;
    });
    if (missing) shown.push(el('li', {}, `Séries non faites : ${missing}`));
    return [el('ul', { className: 'muted small' }, ...shown)];
  }

  function render() {
    for (const id of ['start', 'run', 'end']) $(id).hidden = state.screen !== id;
    if (state.screen === 'start') {
      list($('overview'), (p) => [el('p', { className: 'muted', textContent: `${p.steps.filter((s) => s.kind === 'set').length} × ${p.steps[0].name} · ${amount(p.steps[0])}` })]);
      $('begin').textContent = state.started ? 'Reprendre' : 'Commencer';
    }
    if (state.screen === 'run') renderRun();
    if (state.screen === 'end') {
      list($('summary'), recap);
      $('finish-form').hidden = !!state.sync;
      $('after').hidden = !state.sync;
      $('sent').hidden = state.sync !== 'done';
      $('waiting').hidden = state.sync !== 'waiting';
    }
    tick();
  }

  function tick() {
    const cost = (s) => s.kind === 'set' ? (s.hold ?? 45) : s.seconds;
    const planned = state.parts.reduce((t, p) => t + p.steps.reduce((u, s) => u + cost(s), 0), 0);
    const spent = state.parts.reduce((t, p) => t + p.steps.slice(0, p.at).reduce((u, s) => u + cost(s), 0), 0);
    $('gauge').value = planned ? spent / planned : 0;
    $('elapsed').textContent = `${clock(spent)}/${clock(planned)}`;
    const end = new Date(Date.now() + (planned - spent) * 1000);
    $('finish').textContent = `Fin prévue à ${end.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })}`;
    if (state.screen !== 'run') return;
    const p = part();
    const timed = !!p.endsAt || p.paused;
    $('timer').hidden = !timed;
    if (!timed) return;
    const seconds = left() ?? 0;
    $('timer').textContent = clock(seconds);
    if (seconds === 0) {
      navigator.vibrate?.([200, 100, 200]);
      Beeps.go();
      if (finished(p)) Object.assign(p, { left: null, endsAt: null }); else advance(p);
      save();
      render();
    }
  }

  document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    const action = button.dataset.do;
    if (KEPT.includes(action) && state.screen === 'run') state.history = [...state.history.slice(-30), JSON.stringify(part())];
    if (action === 'open') state.history = [];
    const index = button.dataset.index === undefined ? undefined : Number(button.dataset.index);
    actions[action](Number(button.dataset.part), index);
    save();
    render();
  });
  setInterval(tick, 250);
  render();
})();
