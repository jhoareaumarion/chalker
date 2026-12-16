// Mockup of the run of a PR session (#569): a set can fail, and a lift with no record searches for a first 3RM.
(() => {
  const KEY = 'mock-seance-pr-run-1';
  const set = (reps, load, extra = {}) => ({ kind: 'set', reps, load, ...extra });
  const rest = (seconds) => ({ kind: 'rest', seconds });
  // A: an attempt at a 1RM PR of 105 kg, target 107,5 kg (pr-attempts.md). B: a first 3RM, from the empty bar.
  const plan = () => [
    { short: 'A', title: 'Back squat', scheme: '1RM', pr: 105, target: 107.5, steps: [
      set(5, 52.5, { warmup: true }), rest(90), set(3, 72.5, { warmup: true }), rest(90), set(1, 90, { warmup: true }), rest(180),
      set(1, 100), rest(180), set(1, 105), rest(180), set(1, 107.5, { target: true })] },
    { short: 'B', title: 'Bench press', scheme: 'premier 3RM', search: true, upper: true, steps: [
      set(10, 20, { warmup: true }), rest(120), set(3, 25)] },
  ];
  const fresh = () => ({ screen: 'start', part: 0, sync: null,
    parts: plan().map((p) => ({ ...p, at: 0, left: null, endsAt: null, paused: false, advice: null, asking: false, over: false })) });
  let state = fresh();
  try { state = JSON.parse(localStorage.getItem(KEY)) || state; } catch { /* a mockup: start again */ }

  const $ = (id) => document.getElementById(id);
  const save = () => { try { localStorage.setItem(KEY, JSON.stringify(state)); } catch { /* not kept */ } };
  const el = (tag, props = {}, ...children) => { const n = Object.assign(document.createElement(tag), props); n.append(...children); return n; };
  const clock = (s) => `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  const kg = (load) => `${String(load).replace('.', ',')} kg`;
  const round = (load) => Math.max(20, Math.round(load / 2.5) * 2.5);
  const part = (i = state.part) => state.parts[i];
  const step = (p = part()) => p.steps[p.at];
  const finished = (p) => p.over || p.at >= p.steps.length;
  const sets = (p) => p.steps.filter((s) => s.kind === 'set');
  const left = (p = part()) => p.paused || !p.endsAt ? p.left : Math.max(0, Math.ceil((p.endsAt - Date.now()) / 1000));
  const run = (seconds, p = part()) => Object.assign(p, { left: seconds, endsAt: Date.now() + seconds * 1000, paused: false });
  const pause = (p = part()) => { if (p.endsAt) Object.assign(p, { left: left(p), endsAt: null, paused: true }); };
  const enter = (p = part()) => {
    Object.assign(p, { left: null, endsAt: null, paused: false });
    if (!finished(p) && step(p).kind === 'rest') run(step(p).seconds, p);
  };
  const advance = (p = part()) => { p.at += 1; enter(p); };
  const go = (i) => { pause(); state.part = i; state.screen = 'run'; };
  // The heaviest completed set of 3 of the search: the first 3RM found.
  const found = (p) => Math.max(0, ...p.steps.filter((s) => s.kind === 'set' && !s.warmup && s.result === 'done' && s.reps === 3).map((s) => s.load));
  // A Force set heavier than the PR, done and not failed, becomes a record when the session is saved.
  const record = (p) => {
    if (p.search) { const best = found(p); return best ? { load: best, gain: null } : null; }
    const best = Math.max(0, ...p.steps.filter((s) => s.kind === 'set' && !s.warmup && s.result === 'done').map((s) => s.load));
    return best > p.pr ? { load: best, gain: best - p.pr } : null;
  };
  // Ends a part now: the sets not done yet are dropped from the run.
  const stop = (p = part()) => { p.steps = p.steps.slice(0, p.at + (step(p)?.result ? 1 : 0)); while (p.steps.at(-1)?.kind === 'rest') p.steps.pop(); p.over = true; p.advice = null; p.asking = false; };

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
  function answer(p, left) {
    const s = step(p);
    s.rir = left;
    p.asking = false;
    if (left <= 1) { stop(p); return; }
    const add = left >= 5 ? (p.upper ? 5 : 10) : left >= 3 ? (p.upper ? 2.5 : 5) : 2.5;
    p.steps.push(rest(left <= 3 ? 180 : 120), set(3, s.load + add, { added: add }));
    advance(p);
  }

  const actions = {
    begin() { const i = state.parts.findIndex((p) => !finished(p)); if (i < 0) state.screen = 'end'; else go(i); },
    open(i) { go(i); },
    home() { pause(); state.screen = 'start'; },
    next() { const i = state.parts.findIndex((p, n) => n > state.part && !finished(p)); if (i >= 0) go(i); else { pause(); state.screen = 'end'; } },
    pause() { const p = part(); if (p.paused) run(p.left); else pause(); },
    more() { const p = part(); const s = left() + 15; if (p.paused) p.left = s; else run(s); },
    skip() { const p = part(); step(p).result = 'skipped'; advance(p); },
    stop() { stop(); },
    main() {
      const p = part();
      if (finished(p)) return actions.next();
      const s = step(p);
      if (p.paused) return run(p.left);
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

  const describe = (s) => `${s.reps} × ${kg(s.load)}`;
  const status = (p) => finished(p) ? 'Terminé' : p.at ? 'Commencé' : 'À faire';

  function overview(node, details) {
    node.replaceChildren(...state.parts.map((p, i) => {
      const button = el('button', { type: 'button', className: 'btn' }, el('strong', { textContent: `${p.title} · ${p.scheme}` }), el('span', { textContent: status(p) }));
      Object.assign(button.dataset, { do: 'open', part: i });
      return el('li', {}, button, ...(details ? details(p) : []));
    }));
  }

  function render() {
    for (const id of ['start', 'run', 'end']) $(id).hidden = state.screen !== id;
    if (state.screen === 'start') { overview($('overview')); $('begin').textContent = state.parts.some((p) => p.at) ? 'Reprendre' : 'Commencer'; }
    if (state.screen === 'run') renderRun();
    if (state.screen === 'end') renderEnd();
    tick();
  }

  function renderSteps() {
    $('steps').replaceChildren(...state.parts.map((p, i) => {
      const current = i === state.part;
      const kind = current ? 'current' : finished(p) ? 'done' : p.at ? 'started' : 'todo';
      const button = el('button', { type: 'button', className: `run-step ${kind}` }, el('strong', { textContent: p.short }),
        el('span', { textContent: finished(p) ? '✓' : current ? 'en cours' : ' ' }));
      Object.assign(button.dataset, { do: 'open', part: i });
      button.setAttribute('aria-label', `${p.title}, ${status(p)}`);
      if (current) button.setAttribute('aria-current', 'step');
      return el('li', {}, button);
    }));
  }

  function renderRun() {
    const p = part(), over = finished(p), s = over ? null : step(p);
    const failed = p.advice, asking = p.asking;
    renderSteps();
    $('title').textContent = p.title;
    const work = sets(p).filter((x) => !x.warmup);
    $('round').hidden = over || !s || s.kind !== 'set';
    $('round').textContent = s?.warmup ? 'Échauffement' : p.search ? `3RM · série ${work.indexOf(s) + 1}` : s?.retry ? `${p.scheme} · nouvel essai` : `${p.scheme} · essai ${work.indexOf(s) + 1}/${work.length}`;
    $('phase').textContent = over ? 'Bravo' : failed ? 'Échec' : asking ? 'Série faite' : p.paused ? 'En pause' : s.kind === 'rest' ? 'Récupère' : 'À toi';
    $('name').textContent = over ? `${p.title} terminé` : s.kind === 'rest' ? 'Repos' : describe(s);
    $('target').textContent = '';
    $('target').hidden = true;
    let hint = '';
    if (!over && !failed && !asking && s.kind === 'set') {
      if (s.target) hint = `Ta cible : ${kg(s.load)}, ${kg(s.load - p.pr)} de plus que ton PR.`;
      else if (s.retry) hint = 'Même charge, une seule fois de plus.';
      else if (s.lowered) hint = `Charge baissée après l’échec à ${kg(p.steps.filter((x) => x.result === 'failed').at(-1).load)}.`;
      else if (p.search && s.warmup) hint = 'Barre à vide, pour chauffer le mouvement.';
      else if (p.search && s.added) hint = `+${kg(s.added)} d’après tes reps en réserve.`;
      else if (p.search) hint = 'Une charge légère pour commencer. Après la série, dis combien de reps il te restait.';
    }
    $('hint').textContent = hint;
    $('hint').hidden = !hint;

    // The reps left after a set of the search.
    $('rir').hidden = !asking;
    if (asking) {
      $('rir-values').replaceChildren(...[0, 1, 2, 3, 4, 5].map((n) => {
        const button = el('button', { type: 'button', className: 'btn', textContent: n === 5 ? '5 et +' : String(n) });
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
        ...failed.lower.map((l, n) => choice(`Baisser à ${kg(l)} (−${n ? 5 : 2.5} %)`.replace('.', ','), 'lower', l, failed.retried && !n)),
        choice('Arrêter ce lift', 'stop'));
    }

    // The record the search found, or the PR beaten.
    const best = over ? record(p) : null;
    $('found').hidden = !best;
    if (best) {
      $('found-title').textContent = p.search ? `Ton premier 3RM : ${kg(best.load)}` : `Nouveau PR : ${kg(best.load)}`;
      $('found-text').textContent = p.search ? 'Il devient ton PR quand la séance est validée.' : `+${kg(best.gain)} sur ton 1RM. Il est enregistré quand la séance est validée.`;
    }
    if (over && !best) $('hint').hidden = false, $('hint').textContent = p.search ? 'Aucune série de 3 complète : pas encore de PR.' : `Pas de PR aujourd’hui : ton 1RM reste ${kg(p.pr)}.`;

    const after = over ? null : p.steps.slice(p.at + 1).find((x) => x.kind === 'set');
    const nextPart = state.parts.find((x, n) => n > state.part && !finished(x));
    $('next').hidden = over || failed || asking;
    $('next-name').textContent = after ? describe(after) : p.search ? 'Selon tes reps en réserve' : `Fin : ${p.title}`;
    $('next-detail').textContent = after ? (after.warmup ? 'Échauffement' : after.target ? 'Cible' : '') : nextPart ? `Puis ${nextPart.title}` : 'Puis le récapitulatif';

    const isSet = !over && !failed && !asking && s.kind === 'set';
    $('fail').hidden = !isSet;
    $('main').hidden = !!failed || asking;
    $('main').textContent = over ? (nextPart ? `Passer à : ${nextPart.title}` : 'Voir le récapitulatif') : p.paused ? 'Reprendre' : s.kind === 'rest' ? 'Continuer' : 'Série faite';
    $('pause').hidden = over || !p.endsAt && !p.paused;
    $('more').hidden = over || s.kind !== 'rest';
    $('skip').hidden = !isSet;
    $('stop').hidden = over || !p.search || asking;
  }

  function renderEnd() {
    overview($('summary'), (p) => {
      const lines = p.steps.filter((s) => s.kind === 'set' && s.result).map((s) => {
        const item = el('li', {}, `${describe(s)}${s.warmup ? ' · échauffement' : ''}${s.rir !== undefined ? ` · ${s.rir === 5 ? '5 et +' : s.rir} en réserve` : ''}`);
        if (s.result === 'failed') item.append(' ', el('span', { className: 'tag tag-error', textContent: 'Échec' }));
        if (s.result === 'skipped') item.append(' · passée');
        return item;
      });
      const missing = p.steps.filter((s) => s.kind === 'set' && !s.result).length;
      if (missing) lines.push(el('li', { className: 'muted' }, `${missing} série${missing > 1 ? 's' : ''} non faite${missing > 1 ? 's' : ''}`));
      return [el('ul', { className: 'muted small' }, ...lines)];
    });
    const recorded = state.parts.map((p) => [p, record(p)]).filter(([, r]) => r);
    $('validate').hidden = !!state.sync;
    $('see-prs').hidden = state.sync !== 'done';
    $('sent').hidden = state.sync !== 'done';
    $('waiting').hidden = state.sync !== 'waiting';
    $('prs').hidden = state.sync !== 'done' || !recorded.length;
    $('prs-title').textContent = recorded.length > 1 ? `${recorded.length} nouveaux PR enregistrés !` : 'Nouveau PR enregistré !';
    $('prs-list').replaceChildren(...recorded.map(([p, r]) => el('li', {}, el('strong', { textContent: `${p.title} · ${p.search ? '3RM' : p.scheme}` }), ' ',
      el('span', { className: 'num', textContent: kg(r.load) }), ' ',
      r.gain ? el('span', { className: 'delta-up num', textContent: `▲ +${kg(r.gain)}` }) : el('span', { className: 'tag tag-pr', textContent: 'Premier PR' }))));
  }

  function tick() {
    const all = state.parts.flatMap(sets), done = all.filter((s) => s.result).length;
    $('gauge').value = all.length ? done / all.length : 0;
    // A search adds its sets as it goes: no total until it ends.
    const open = state.parts.some((p) => p.search && !finished(p));
    $('elapsed').textContent = `${done} série${done > 1 ? 's' : ''} ${open ? 'faite' + (done > 1 ? 's' : '') : `sur ${all.length}`}`;
    $('gauge').hidden = open;
    if (state.screen !== 'run') return;
    const p = part(), s = finished(p) ? null : step(p);
    const timed = s?.kind === 'rest' && !p.advice;
    $('timer').hidden = !timed;
    if (!timed) return;
    const seconds = left() ?? s.seconds;
    $('timer').textContent = clock(seconds);
    if (seconds === 0) { navigator.vibrate?.([200, 100, 200]); Beeps.go(); advance(p); save(); render(); }
  }

  document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-do]');
    if (!button) return;
    actions[button.dataset.do](Number(button.dataset.part), button.dataset.index === undefined ? undefined : Number(button.dataset.index));
    save();
    render();
  });
  setInterval(tick, 250);
  render();
})();
