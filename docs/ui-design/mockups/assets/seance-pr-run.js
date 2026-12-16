// Mockup of the run of a PR session (#569) on the run screen of the app: a set can fail, and a lift with no record
// searches for a first 3RM. Script only switches states; nothing here is the application.
(() => {
  const KEY = 'mock-seance-pr-run-2';
  const set = (reps, load, extra = {}) => ({ kind: 'set', reps, load, ...extra });
  const rest = (seconds) => ({ kind: 'rest', seconds });
  // A: an attempt at a 1RM PR of 105 kg, target 107,5 kg (pr-attempts.md). B: a first 3RM, from the empty bar.
  const plan = () => [
    { short: 'A', title: 'Force A', lift: 'Back squat', scheme: '1RM', pr: 105, steps: [
      set(5, 52.5, { warmup: true }), rest(90), set(3, 72.5, { warmup: true }), rest(90), set(1, 90, { warmup: true }), rest(180),
      set(1, 100), rest(180), set(1, 105), rest(180), set(1, 107.5, { target: true })] },
    { short: 'B', title: 'Force B', lift: 'Bench press', scheme: 'premier 3RM', search: true, upper: true, steps: [
      set(10, 20, { warmup: true }), rest(120), set(3, 25)] },
  ];
  const fresh = () => ({ screen: 'start', part: 0, bar: 20, bars: false, sync: null, started: null, history: [],
    parts: plan().map((p) => ({ ...p, at: 0, left: null, endsAt: null, paused: false, advice: null, asking: false, over: false })) });
  let state = fresh();
  try { state = JSON.parse(localStorage.getItem(KEY)) || state; } catch { /* a mockup: start again */ }

  const $ = (id) => document.getElementById(id);
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* not kept */ } };
  const el = (tag, props = {}, ...children) => { const n = Object.assign(document.createElement(tag), props); n.append(...children); return n; };
  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const num = (n) => String(n).replace('.', ',');
  const kg = (load) => `${num(load)} kg`;
  const round = (load) => Math.max(20, Math.round(load / 2.5) * 2.5);
  const part = (i = state.part) => state.parts[i];
  const step = (p = part()) => p.steps[p.at];
  const finished = (p) => p.over || p.at >= p.steps.length;
  const sets = (p) => p.steps.filter((s) => s.kind === 'set');
  const nextPart = () => state.parts.findIndex((p, n) => n > state.part && !finished(p));

  // The plates of one side, the largest first (BarbellPlates); null when no plates make the load.
  const SIZES = [25, 20, 15, 10, 5, 2.5, 1.25];
  function side(load) {
    let left = (load - state.bar) / 2;
    const used = [];
    for (const size of SIZES) while (left >= size - 1e-9) { used.push(size); left -= size; }
    return left > 1e-9 ? null : used;
  }
  const plates = (load) => load < state.bar ? 'Moins que la barre'
    : !side(load) ? 'Impossible à charger exactement'
    : side(load).length ? `${side(load).map(num).join(' + ')} par côté` : 'Barre seule';
  // The plates to have at hand: for each size, the most one planned set needs, both sides counted.
  function platesNeeded(steps) {
    const most = {};
    for (const s of steps) {
      if (s.kind !== 'set' || s.load < state.bar || !side(s.load)) continue;
      const count = {};
      for (const size of side(s.load)) count[size] = (count[size] ?? 0) + 1;
      for (const [size, n] of Object.entries(count)) most[size] = Math.max(most[size] ?? 0, n);
    }
    return Object.entries(most).map(([size, n]) => [Number(size), n]).sort((a, b) => b[0] - a[0]);
  }

  // Time is read from the clock, not counted, so a locked screen loses nothing.
  const left = (p = part()) => p.paused || !p.endsAt ? p.left : Math.max(0, Math.ceil((p.endsAt - Date.now()) / 1000));
  const run = (seconds, p = part()) => Object.assign(p, { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  const pause = (p = part()) => { if (p.endsAt) Object.assign(p, { left: left(p), endsAt: null, paused: true }); };
  const enter = (p = part()) => {
    Object.assign(p, { left: null, endsAt: null, paused: false });
    if (!finished(p) && step(p).kind === 'rest') run(step(p).seconds, p);
    // The rest between two parts, while the next one is set up.
    if (finished(p) && nextPart() >= 0) run(180, p);
  };
  const advance = (p = part()) => { p.at += 1; enter(p); };
  const go = (i) => { pause(); state.part = i; state.screen = 'run'; if (!part().at) enter(); };
  // The heaviest completed set of 3 of the search: the first 3RM found.
  const found = (p) => Math.max(0, ...p.steps.filter((s) => s.kind === 'set' && !s.warmup && s.result === 'done' && s.reps === 3).map((s) => s.load));
  // A Force set heavier than the PR, done and not failed, becomes a record when the session is saved.
  const record = (p) => {
    if (p.search) { const best = found(p); return best ? { load: best, gain: null } : null; }
    const best = Math.max(0, ...p.steps.filter((s) => s.kind === 'set' && !s.warmup && s.result === 'done').map((s) => s.load));
    return best > p.pr ? { load: best, gain: best - p.pr } : null;
  };
  // Ends a part now: the sets not done yet are dropped from the run.
  const stop = (p = part()) => {
    p.steps = p.steps.slice(0, p.at + (step(p)?.result ? 1 : 0));
    while (p.steps.at(-1)?.kind === 'rest') p.steps.pop();
    Object.assign(p, { over: true, advice: null, asking: false });
    enter(p);
  };

  // After a failed attempt (pr-attempts.md): retry the load once after a long rest, or lower it by 2,5 to 5 %.
  function advise(p, failed) {
    const lower = [...new Set([round(failed.load * 0.975), round(failed.load * 0.95)])].filter((l) => l < failed.load);
    p.advice = { load: failed.load, retried: !!failed.retry, lower };
  }
  // One more attempt after the failed set: a retry keeps the attempts still planned, a lower load ends the lift.
  function attempt(p, load, extra) {
    const kept = extra.retry ? p.steps.slice(p.at + 1) : [];
    p.steps = [...p.steps.slice(0, p.at + 1), rest(180), set(p.steps[p.at].reps, load, extra), ...kept];
    p.advice = null;
    advance(p);
  }
  // The next set of the search, from the reps left (lift-links.md).
  function answer(p, reserve) {
    const s = step(p);
    s.rir = reserve;
    p.asking = false;
    if (reserve <= 1) { stop(p); return; }
    const add = reserve >= 5 ? (p.upper ? 5 : 10) : reserve >= 3 ? (p.upper ? 2.5 : 5) : 2.5;
    p.steps.push(rest(reserve <= 3 ? 180 : 120), set(3, s.load + add, { added: add }));
    advance(p);
  }

  const actions = {
    bars() { state.bars = !state.bars; },
    bar(_, kgs) { state.bar = kgs; },
    begin() { state.started ??= Date.now(); const i = state.parts.findIndex((p) => !finished(p)); if (i < 0) state.screen = 'end'; else go(i); },
    open(i) { state.started ??= Date.now(); go(i); },
    home() { pause(); state.screen = 'start'; },
    pause() { const p = part(); if (p.paused) run(p.left); else pause(); },
    more() { const p = part(); const s = left() + 15; if (p.paused) p.left = s; else run(s); },
    undo() { const back = state.history.pop(); if (back) state.parts[state.part] = JSON.parse(back); },
    skip() { const p = part(); step(p).result = 'skipped'; advance(p); },
    stop() { stop(); },
    less(_, i) { const s = part().steps[i]; s.reps = Math.max(0, s.reps - 1); s.changed = true; },
    plus(_, i) { const s = part().steps[i]; s.reps += 1; s.changed = true; },
    lighter(_, i) { const s = part().steps[i]; s.load = Math.max(0, s.load - 2.5); s.changed = true; },
    heavier(_, i) { const s = part().steps[i]; s.load += 2.5; s.changed = true; },
    main() {
      const p = part();
      if (finished(p)) { const n = nextPart(); if (n >= 0) go(n); else { pause(); state.screen = 'end'; } return; }
      const s = step(p);
      if (p.paused && s.kind === 'rest') return run(p.left);
      if (s.kind === 'rest') return advance(p);
      s.result = 'done';
      if (p.search && !s.warmup) { p.asking = true; return; }
      advance(p);
    },
    fail() {
      const p = part(), s = step(p);
      s.result = 'failed';
      if (p.search) { stop(p); return; }
      if (s.warmup) { advance(p); return; }
      advise(p, s);
    },
    rir(_, value) { answer(part(), value); },
    retry() { const p = part(); attempt(p, p.advice.load, { retry: true }); },
    lower(_, load) { const p = part(); attempt(p, load, { lowered: true }); },
    validate() { state.sync = $('offline').checked ? 'waiting' : 'done'; },
    reset() { state = fresh(); },
  };
  // What « Série précédente » can take back.
  const KEPT = ['main', 'fail', 'rir', 'retry', 'lower', 'skip', 'stop'];

  const describe = (s) => `${s.reps} × ${kg(s.load)}`;
  const status = (p) => finished(p) ? 'Terminée' : p.at ? 'Commencée' : 'À faire';

  function list(node, details = () => []) {
    node.replaceChildren(...state.parts.map((p, i) => {
      const button = el('button', { type: 'button', className: 'btn run-part-row' }, el('strong', { textContent: p.title }), el('span', { textContent: status(p) }));
      Object.assign(button.dataset, { do: 'open', part: i });
      return el('li', {}, button, ...details(p));
    }));
  }

  function renderStart() {
    $('bar-name').textContent = `1 × Barre ${state.bar} kg`;
    $('bar-change').setAttribute('aria-expanded', String(state.bars));
    $('bars').hidden = !state.bars;
    for (const radio of document.querySelectorAll('input[name=bar]')) radio.checked = Number(radio.value) === state.bar;
    $('plates-for').textContent = `Disques pour la barre de ${state.bar} kg`;
    $('plates').replaceChildren(...platesNeeded(state.parts.flatMap((p) => p.steps)).map(([size, n]) => {
      const li = el('li', { className: 'gear' });
      li.innerHTML = `<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false"><circle class="lp-limb" cx="24" cy="24" r="${(9 + 11 * Math.sqrt(size / 25)).toFixed(1)}"/><circle class="lp-solid" cx="24" cy="24" r="2.6"/></svg>`;
      li.append(el('span', { className: 'gear-name num', textContent: `${2 * n} × ${kg(size)}` }), ' ', el('span', { className: 'gear-note', textContent: `${n} par côté` }));
      return li;
    }));
    list($('overview'), (p) => [el('p', { className: 'muted', textContent: `${p.lift} · ${p.scheme}` })]);
    $('begin').textContent = state.started ? 'Reprendre' : 'Commencer';
  }

  function render() {
    for (const id of ['start', 'run', 'end']) $(id).hidden = state.screen !== id;
    if (state.screen === 'start') renderStart();
    if (state.screen === 'run') renderRun();
    if (state.screen === 'end') renderEnd();
    tick();
  }

  function renderParts() {
    const next = nextPart();
    $('parts').replaceChildren(...state.parts.map((p, i) => {
      const current = i === state.part;
      const kind = current ? 'current' : finished(p) ? 'done' : i === next ? 'next' : p.at ? 'started' : 'todo';
      const button = el('button', { type: 'button', className: `run-part ${kind}` }, el('strong', { textContent: p.short }),
        el('span', { textContent: finished(p) ? '✓' : current ? 'en cours' : kind === 'next' ? 'ensuite' : ' ' }));
      Object.assign(button.dataset, { do: 'open', part: i });
      button.setAttribute('aria-label', `${p.title}, ${status(p)}`);
      if (current) button.setAttribute('aria-current', 'step');
      const item = el('li', {});
      if (i) { const sep = el('span', { className: 'run-sep', textContent: '»' }); sep.setAttribute('aria-hidden', 'true'); item.append(sep); }
      item.append(button);
      return item;
    }));
  }

  function stepper(index, value, unit, changed, down, up, what) {
    const box = el('div', { className: changed ? 'run-stepper changed' : 'run-stepper' });
    const button = (action, text, label) => {
      const b = el('button', { type: 'button', className: 'btn', textContent: text });
      Object.assign(b.dataset, { do: action, index });
      b.setAttribute('aria-label', `${label} ${what}, ${part().lift}`);
      return b;
    };
    box.append(button(down, '−', 'Moins de'), el('p', {}, el('strong', { textContent: value }), el('span', { textContent: unit })), button(up, '+', 'Plus de'));
    return box;
  }

  function setRow(index) {
    const s = part().steps[index];
    return el('div', { className: 'run-set' },
      stepper(index, String(s.reps), 'reps', s.changed, 'less', 'plus', 'reps'),
      stepper(index, num(s.load), 'kg', s.changed, 'lighter', 'heavier', 'kg'),
      barbell(s.load));
  }

  // The loaded bar, drawn: the same plates on each side, the heaviest against the collar. A bumper plate carries its
  // weight inside; a small change plate has it underneath.
  const PLATE = { 25: [88, 20], 20: [82, 18], 15: [74, 16], 10: [64, 14], 5: [46, 11], 2.5: [36, 9], 1.25: [28, 8] };
  function barbell(load) {
    const used = load >= state.bar ? side(load) : null;
    const box = el('div', { className: 'run-plates' });
    // The sleeves hold the longest stack: one plate of each size, 78,75 kg a side. The grip between the collars is
    // the widest part, as on a real bar.
    const stack = Object.values(PLATE).reduce((sum, [, w]) => sum + w + 2, 0);
    const W = 380, sleeve = stack + 4, inner = 4 + sleeve, outer = W - 4 - sleeve;
    let body = `<line class="bb-sleeve" x1="4" y1="50" x2="${inner}" y2="50"/><line class="bb-sleeve" x1="${outer}" y1="50" x2="${W - 4}" y2="50"/>`
      + `<line class="bb-grip" x1="${inner + 6}" y1="50" x2="${outer - 6}" y2="50"/><rect class="bb-collar" x="${inner}" y="41" width="6" height="18" rx="1"/><rect class="bb-collar" x="${outer - 6}" y="41" width="6" height="18" rx="1"/>`;
    let right = outer + 1, left = inner - 1, small = 0;
    for (const size of used ?? []) {
      const [h, w] = PLATE[size];
      const bumper = size >= 10;
      for (const x of [right, left - w]) {
        body += `<rect class="${bumper ? 'bb-plate' : 'bb-plate bb-change'}" x="${x}" y="${50 - h / 2}" width="${w}" height="${h}" rx="2"/>`;
        const cx = x + w / 2;
        body += bumper
          ? `<text class="bb-in" x="${cx}" y="50" transform="rotate(-90 ${cx} 50)" text-anchor="middle" dominant-baseline="central">${num(size)}</text>`
          : `<text class="bb-kg" x="${cx}" y="${102 + (small % 2) * 14}" text-anchor="middle">${num(size)}</text>`;
      }
      if (!bumper) small += 1;
      right += w + 2;
      left -= w + 2;
    }
    box.innerHTML = `<svg viewBox="0 0 ${W} ${small ? 122 : 98}" role="img" aria-label="${plates(load)}">${body}</svg>`;
    // Said in words when the drawing has nothing to show.
    if (!used?.length) box.append(el('p', { textContent: plates(load) }));
    return box;
  }

  // What to set up during the rest between two parts: the next one, its lift and what it needs.
  function setUp() {
    const n = state.parts[nextPart()];
    const needed = platesNeeded(n.steps);
    return [el('p', { className: 'eyebrow', textContent: `Prépare ${n.title}` }),
      el('ul', { className: 'run-steps-list' }, el('li', { textContent: `${n.lift} · ${n.scheme}` }), el('li', { textContent: `1 × Barre ${state.bar} kg` }),
        ...(needed.length ? [el('li', { textContent: `Disques : ${needed.map(([size, c]) => `${2 * c} × ${kg(size)}`).join(', ')}` })] : []))];
  }

  function renderRun() {
    const p = part(), over = finished(p), s = over ? null : step(p);
    const failed = p.advice, asking = p.asking, following = nextPart();
    const between = over && following >= 0;
    renderParts();
    $('title').textContent = p.title;
    const work = sets(p).filter((x) => !x.warmup);
    $('round').hidden = !s || s.kind !== 'set';
    $('round').textContent = !s ? '' : s.warmup ? 'Éch.' : p.search ? `Série de 3 n° ${work.indexOf(s) + 1}` : s.retry ? 'Nouvel essai' : `Essai ${work.indexOf(s) + 1}/${work.length}`;
    $('phase').textContent = between ? 'Récupère' : over ? 'Bravo' : failed ? 'Échec' : asking ? 'Série terminée' : p.paused ? 'En pause' : s.kind === 'rest' ? 'Récupère' : 'À toi';
    $('name').textContent = over ? `${p.lift} terminé` : p.lift;
    $('name').hidden = !!s && s.kind === 'rest';
    $('target').textContent = over ? '' : s.kind === 'rest' ? '' : `${p.search ? '3RM' : p.scheme}${s.warmup ? ' · échauffement' : s.target ? ` · cible, +${kg(s.load - p.pr)}` : ''}`;
    $('sets').replaceChildren(...(s?.kind === 'set' && !failed && !asking ? [setRow(p.at)] : between ? setUp() : []));
    let hint = '';
    if (s?.kind === 'set' && !failed && !asking) {
      if (s.retry) hint = 'Même charge, une seule fois de plus.';
      else if (s.lowered) hint = 'Charge baissée après l’échec.';
      else if (p.search && s.warmup) hint = 'Barre à vide, pour chauffer le mouvement.';
      else if (p.search && s.added) hint = `+${kg(s.added)} d’après tes reps en réserve.`;
      else if (p.search) hint = 'Une charge légère pour commencer. Après la série, dis combien de reps il te restait.';
    }
    const best = over ? record(p) : null;
    if (over && !best) hint = p.search ? 'Aucune série de 3 complète : pas encore de PR.' : `Pas de PR aujourd’hui : ton 1RM reste ${kg(p.pr)}.`;
    // The end of a lift says its result under its name, before what to set up next.
    if (over) { $('target').textContent = hint; hint = ''; }
    $('hint').textContent = hint;
    $('hint').hidden = !hint;

    // The reps left after a set of the search.
    $('rir').hidden = !asking;
    if (asking) {
      $('rir-values').replaceChildren(...[0, 1, 2, 3, 4, 5].map((n) => {
        const button = el('button', { type: 'button', className: 'btn', textContent: n === 5 ? '5+' : String(n) });
        Object.assign(button.dataset, { do: 'rir', index: n });
        button.setAttribute('aria-label', n === 5 ? '5 reps ou plus en réserve' : `${n} rep${n > 1 ? 's' : ''} en réserve`);
        return button;
      }));
    }

    // What to do after a failed attempt.
    $('advice').hidden = !failed;
    if (failed) {
      $('advice-title').textContent = `Échec à ${kg(failed.load)}`;
      $('advice-text').textContent = failed.retried
        ? 'Tu as déjà retenté cette charge. Baisse-la, ou arrête là pour aujourd’hui : la série est notée en échec.'
        : 'Ça arrive. Récupère 3 min, puis retente la même charge une fois, ou baisse-la de 2,5 à 5 %.';
      const choice = (text, action, index, primary) => {
        const b = el('button', { type: 'button', className: primary ? 'btn btn-primary' : 'btn', textContent: text });
        Object.assign(b.dataset, { do: action, index: index ?? '' });
        return b;
      };
      $('advice-choices').replaceChildren(
        ...(failed.retried ? [] : [choice(`Retenter ${kg(failed.load)}`, 'retry', null, true)]),
        ...failed.lower.map((l, n) => choice(`Baisser à ${kg(l)} (−${n ? '5' : '2,5'} %)`, 'lower', l, failed.retried && !n)),
        choice('Arrêter ce lift', 'stop'));
    }

    // The record the search found, or the PR beaten.
    $('found').hidden = !best;
    if (best) {
      $('found-title').textContent = p.search ? `Ton premier 3RM : ${kg(best.load)}` : `Nouveau PR : ${kg(best.load)}`;
      $('found-text').textContent = p.search ? 'Il devient ton PR quand la séance est validée.' : `+${kg(best.gain)} sur ton 1RM. Il est enregistré quand la séance est validée.`;
    }
    $('stop').hidden = over || !p.search || asking || s.warmup;

    const afterAt = over ? -1 : p.steps.findIndex((x, n) => n > p.at);
    const after = afterAt < 0 ? null : p.steps[afterAt];
    $('next').hidden = between || !!failed || asking;
    $('next-name').textContent = after ? (after.kind === 'rest' ? 'Repos' : p.lift) : p.search && !over ? 'Selon tes reps en réserve' : `Fin : ${p.title}`;
    $('next-detail').textContent = after ? (after.kind === 'rest' ? clock(after.seconds) : describe(after))
      : following >= 0 ? `Puis ${state.parts[following].title}` : 'Puis le récapitulatif';

    const isSet = s?.kind === 'set' && !failed && !asking;
    $('fail').hidden = !isSet;
    $('main').hidden = !!failed || asking;
    $('main').textContent = between ? 'Passer le repos' : over ? 'Voir le récapitulatif' : s.kind === 'rest' ? 'Passer le repos' : 'Série terminée';
    const timing = !!p.endsAt || p.paused;
    $('pause').disabled = !timing;
    $('pause').setAttribute('aria-label', p.paused ? 'Reprendre' : 'Pause');
    $('pause').querySelector('use').setAttribute('href', p.paused ? '#i-play' : '#i-pause');
    $('more').disabled = !timing;
    $('skip').disabled = !isSet;
    $('undo').disabled = !state.history.length;
  }

  function renderEnd() {
    list($('summary'), (p) => {
      const lines = p.steps.filter((s) => s.kind === 'set' && s.result).map((s) => {
        const item = el('li', {}, `${describe(s)}${s.warmup ? ' · éch.' : ''}${s.rir !== undefined ? ` · ${s.rir === 5 ? '5+' : s.rir} en réserve` : ''}`);
        if (s.result === 'failed') item.append(' ', el('span', { className: 'tag tag-error', textContent: 'Échec' }));
        if (s.result === 'skipped') item.append(' · passée');
        return item;
      });
      const missing = p.steps.filter((s) => s.kind === 'set' && !s.result).length;
      if (missing) lines.push(el('li', {}, `Séries non faites : ${missing}`));
      return [el('p', { className: 'muted', textContent: p.lift }), el('ul', { className: 'muted small' }, ...lines)];
    });
    const recorded = state.parts.map((p) => [p, record(p)]).filter(([, r]) => r);
    $('finish-form').hidden = !!state.sync;
    $('after').hidden = !state.sync;
    $('sent').hidden = state.sync !== 'done';
    $('waiting').hidden = state.sync !== 'waiting';
    $('prs').hidden = state.sync !== 'done' || !recorded.length;
    $('prs-title').textContent = recorded.length > 1 ? `${recorded.length} nouveaux PR enregistrés !` : 'Nouveau PR enregistré !';
    $('prs-list').replaceChildren(...recorded.map(([p, r]) => el('li', {}, el('strong', { textContent: `${p.lift} · ${p.search ? '3RM' : p.scheme}` }), ' ',
      el('span', { className: 'num', textContent: kg(r.load) }), ' ',
      r.gain ? el('span', { className: 'delta-up num', textContent: `▲ +${kg(r.gain)}` }) : el('span', { className: 'tag tag-pr', textContent: 'Premier PR' }))));
  }

  function tick() {
    // Planned time: 45 s a set and the rests; a search adds its sets as it goes.
    const cost = (s) => s.kind === 'set' ? 45 : s.seconds;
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
    const index = action === 'bar' ? Number(button.value) : button.dataset.index === undefined || button.dataset.index === '' ? undefined : Number(button.dataset.index);
    actions[action](Number(button.dataset.part), index);
    save();
    render();
  });
  setInterval(tick, 250);
  render();
})();
