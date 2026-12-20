// Mockup only (#766): a session of older formats, corrected for real. The pages are drawn from what this tab keeps.
(function () {
  var KEY = 'cas:draft', SAVED = 'cas:saved';
  var page = location.pathname.split('/').pop().replace('.html', '');
  var read = function (k) { try { return JSON.parse(sessionStorage.getItem(k)); } catch (e) { return null; } };
  var write = function (k, v) { try { sessionStorage.setItem(k, JSON.stringify(v)); } catch (e) { /* nothing is kept */ } };
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var all = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var esc = function (t) { return String(t).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; }); };
  var icon = function (n) { return '<svg class="icon" aria-hidden="true" focusable="false"><use href="#i-' + n + '"/></svg>'; };
  var same = function (n, v, kg) { var s = []; for (var i = 0; i < n; i += 1) { s.push({ v: v, kg: kg }); } return s; };
  var each = function (vs, kgs) { return vs.map(function (v, i) { return { v: v, kg: kgs && kgs[i] }; }); };
  var start = {
    parts: [
      { id: 'echauffement', type: 'Renfo', warm: true, lines: [
        { name: 'Row erg', fig: 'row-erg', unit: 'min', sets: same(1, 5) },
        { name: 'Ring row', fig: 'ring-row', unit: 'reps', sets: each([12, 9]) }] },
      { id: 'renfo', type: 'Renfo', lines: [
        { name: 'DB Row', fig: 'db-row', unit: 'reps', pair: true, sets: same(4, 10, '17,5') },
        { name: 'Bench press', fig: 'bench-press', unit: 'reps', sets: [{ v: 10, kg: '20', warm: true }, { v: 8, kg: '40' }, { v: 10, kg: '35' }, { v: 12, kg: '35' }] },
        { rest: 75 }] },
      { id: 'emom-2min', type: 'EMOM', every: 120, count: 5, lines: [
        { name: 'Echo bike', fig: 'echo-bike', unit: 'cal', sets: same(5, 15) },
        { name: 'Pull-up', fig: 'pull-up', unit: 'reps', sets: each([7, 5, 5, 4, 3]) }] },
      { id: 'emom-series', type: 'EMOM', every: 60, count: 12, lines: [
        { name: 'Wall ball', fig: 'wall-ball', unit: 'reps', sets: same(4, 15, '9') },
        { name: 'Burpee', fig: 'burpee', unit: 'reps', sets: same(4, 12) },
        { name: 'Box jump', fig: 'box-jump', unit: 'reps', sets: same(4, 14) }] },
      { id: 'fortime', type: 'For Time', rounds: 2, text: 'Repos 3 min entre les deux.', lines: [
        { name: 'Pull-up', fig: 'pull-up', unit: 'reps', sets: same(1, 18) },
        { name: 'Thruster', fig: 'thruster', unit: 'reps', sets: same(1, 12, '40') }] }
    ]
  };
  if (page === 'modifier-cas') { all('iframe[data-p]').forEach(function (f) { f.src = f.getAttribute('src') + '?p=' + f.dataset.p; }); return; }
  var saved = read(SAVED) || start, state = read(KEY) || JSON.parse(JSON.stringify(saved));
  var keep = function () { write(KEY, state); };
  var clock = function (s) { return Math.floor(s / 60) + ':' + ('0' + s % 60).slice(-2); };
  var alike = function (a, f) { return a.every(function (x) { return x[f] === a[0][f]; }); };
  var isSame = function (l) { return alike(l.sets, 'v') && alike(l.sets, 'kg') && alike(l.sets, 'warm'); };
  var load = function (kg, l) { return kg ? kg + '\u00a0kg' + (l.pair ? '\u00a0×2' : '') : ''; };
  var measure = function (v, l) { return l.unit === 's' ? clock(v) : v + '\u00a0' + l.unit; };
  // What is said of a movement: « 4 × 10 reps · 17,5 kg ×2 », or « 10 · 8 · 10 · 12 reps · 20 à 40 kg » when its sets differ.
  var said = function (l, p) {
    // A rest is taken after each set: as many as the movements of the part have.
    if (l.rest) { var rests = Math.max.apply(null, p.lines.map(function (x) { return x.rest ? 1 : x.sets.length; })); return (rests > 1 ? rests + '\u00a0×\u00a0' : '') + clock(l.rest); }
    var s = l.sets, n = s.length, one = s[0];
    var what = alike(s, 'v') ? (n > 1 ? n + '\u00a0×\u00a0' : '') + measure(one.v, l) : s.map(function (x) { return l.unit === 's' ? clock(x.v) : x.v; }).join('\u00a0· ') + (l.unit === 's' ? '' : '\u00a0' + l.unit);
    var kgs = s.map(function (x) { return x.kg; }).filter(Boolean), num = function (t) { return Number(t.replace(',', '.')); };
    if (!kgs.length) { return what; }
    kgs.sort(function (a, b) { return num(a) - num(b); });
    return what + ' · ' + (kgs[0] === kgs[kgs.length - 1] ? load(kgs[0], l) : kgs[0] + ' à ' + load(kgs[kgs.length - 1], l));
  };
  var time = function (p) { return p.count + ' intervalles de ' + clock(p.every); };
  var title = function (p) { return p.type + (p.every ? ' ' + Math.round(p.every * p.count / 60) + '′' : '') + (p.warm ? ' · échauffement' : ''); };
  var figure = function (l) { if (l.rest) { l = { fig: 'rest' }; } return l.svg || (l.fig ? '<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false"><use href="#fig-' + l.fig + '"/></svg>' : ''); };
  var at = (new URLSearchParams(location.search).get('p') || '').split('/');
  var part = state.parts.filter(function (p) { return p.id === at[0]; })[0] || state.parts[1];
  var line = part.lines[Number(at[1])] || part.lines[0];
  var number = state.parts.indexOf(part) + 1;
  var toPart = 'modifier-cas-partie.html?p=' + part.id;
  var put = function (s, t) { all(s).forEach(function (e) { e.textContent = t; }); };
  all('[data-to-part]').forEach(function (a) { a.href = toPart; });
  var done = function (f) { $('main form').addEventListener('submit', function (e) { e.preventDefault(); if (f() === false) { return; } keep(); location.href = toPart; }); };

  // --- The session, read or edited.
  if (page === 'modifier-cas-seance' || page === 'modifier-cas-edition') {
    var editing = page === 'modifier-cas-edition';
    if (!editing) { state = saved; try { sessionStorage.removeItem(KEY); } catch (e) { /* nothing was kept */ } }
    var draw = function () {
      $('[data-parts]').innerHTML = state.parts.map(function (p, i) {
        var t = esc(title(p));
        var head = '<h2 class="part-label" id="c' + i + '"><span class="part-kind">' + t + '</span></h2>';
        return '<section class="card stack-sm" aria-labelledby="c' + i + '">' + (editing ? '<div class="session-head">' + head + '<span class="row-end session-head-chev"><a class="btn btn-ghost btn-icon" href="modifier-cas-partie.html?p=' + p.id + '" aria-label="Modifier ' + t + '">' + icon('edit') + '</a></span></div>' : head)
          + (p.every ? '<p class="muted num">' + time(p) + '</p>' : '')
          + (p.rounds ? '<h3 class="label">' + p.rounds + ' round' + (p.rounds > 1 ? 's' : '') + '</h3>' : '') + '<ul class="movement-lines">' + p.lines.map(function (l) { return '<li class="has-figure">' + figure(l) + '<div class="line-body">' + esc(l.rest ? 'Repos' : l.name) + ' – <span class="num">' + esc(said(l, p)) + '</span></div></li>'; }).join('') + '</ul>'
          + (p.text ? '<p class="muted">' + esc(p.text) + '</p>' : '') + '</section>';
      }).join('');
    };
    draw();
    if (editing) {
      all('[data-leave]').forEach(function (a) {
        a.addEventListener('click', function (e) { if (JSON.stringify(state) !== JSON.stringify(saved) && !confirm('Abandonner tes modifications\u00a0? Elles ne sont pas enregistrées.')) { e.preventDefault(); } });
      });
      $('main form').addEventListener('submit', function () { write(SAVED, state); });
    }
    return;
  }

  // --- A part, whole.
  if (page === 'modifier-cas-partie') {
    var added = read('mix:fait');
    try { ['mix:fait', 'mix:retour', 'mix:ouvert'].forEach(function (k) { sessionStorage.removeItem(k); }); } catch (e) { /* nothing was kept */ }
    if (added && added.name) {
      var m = /^(\d+)(?::(\d+))?\s*(reps|cal|m)?(?:\s·\s([\d,]+)\skg(\s×2)?)?/.exec(added.said.replace(/\u00a0/g, ' ')) || [0, 10];
      var like = part.lines.filter(function (l) { return !l.rest; })[0];
      part.lines.push({ name: added.name, svg: added.figure, unit: m[2] ? 's' : m[3] || 'reps', pair: Boolean(m[5]), sets: same(like ? like.sets.length : 1, m[2] ? Number(m[1]) * 60 + Number(m[2]) : Number(m[1]), m[4]), fresh: true });
      keep();
    }
    put('[data-eyebrow]', 'Partie ' + number); put('h1', part.type);
    $('[data-every]').hidden = !part.every; $('[data-rounds]').hidden = !part.rounds; $('#rounds').value = part.rounds || 1;
    $('[data-rounds]').addEventListener('click', function () { setTimeout(function () { if (part.rounds) { part.rounds = Number($('#rounds').value); keep(); } }); });
    $('#rounds').addEventListener('input', function () { part.rounds = Number(this.value) || 1; keep(); });
    if (part.every) { put('[data-time-said]', time(part)); }
    $('[data-every] a').href = 'modifier-cas-temps.html?p=' + part.id;
    $('[data-text]').hidden = part.text === undefined; $('#texte').value = part.text || '';
    $('[data-warm]').hidden = part.type !== 'Renfo'; $('#warm').checked = Boolean(part.warm);
    $('#texte').addEventListener('input', function () { part.text = this.value; keep(); });
    $('#warm').addEventListener('change', function () { part.warm = this.checked; keep(); });
    var rows = function () {
      var last = part.lines.length - 1;
      $('[data-rows]').innerHTML = part.lines.map(function (l, i) {
        var name = esc(l.rest ? 'Repos' : l.name), b = function (mv, label, ic, off) { return '<button type="button" class="btn btn-ghost btn-icon' + (mv === 'remove' ? ' btn-danger' : '') + '" data-mv="' + mv + '" data-i="' + i + '" aria-label="' + label + ' ' + name + '"' + (off ? ' disabled' : '') + '>' + icon(ic) + '</button>'; };
        return '<li class="mv-item mock-mv"' + (l.fresh ? ' data-new' : '') + '><a class="row mv-head" href="' + (l.rest ? 'modifier-cas-repos' : 'modifier-cas-mouvement') + '.html?p=' + part.id + '/' + i + '">' + figure(l) + '<span class="mv-title"><span class="row-title">' + name + '</span> <span class="mv-sum num">' + esc(said(l, part)) + '</span></span></a><div class="mock-mv-acts">' + b('up', 'Monter', 'up', i === 0) + b('down', 'Descendre', 'down', i === last) + b('remove', 'Retirer', 'trash', last === 0) + '</div></li>';
      }).join('');
    };
    rows();
    $('[data-rows]').addEventListener('click', function (e) {
      var b = e.target.closest('[data-mv]'); if (!b) { return; }
      var i = Number(b.dataset.i), l = part.lines.splice(i, 1)[0], to = { up: i - 1, down: i + 1 }[b.dataset.mv];
      if (to !== undefined) { part.lines.splice(to, 0, l); }
      keep(); rows();
      var again = $('[data-mv="' + b.dataset.mv + '"][data-i="' + (to === undefined ? Math.min(i, part.lines.length - 1) : to) + '"]');
      (again && !again.disabled ? again : $('[data-mv]:not(:disabled)') || $('[data-rows] a')).focus();
    });
    $('[data-add]').href = 'modifier-mix-partie-mouvements.html#' + { Renfo: 'renfo', EMOM: 'emom', 'For Time': 'fortime' }[part.type];
    $('[data-add]').addEventListener('click', function () { write('mix:retour', toPart); try { sessionStorage.removeItem('mix:ouvert'); } catch (e) { /* nothing was kept */ } });
    $('main form').addEventListener('submit', function () { part.lines.forEach(function (l) { delete l.fresh; }); keep(); });
    return;
  }

  // --- A movement: the same sets, or one row per set.
  if (page === 'modifier-cas-mouvement') {
    var sets = JSON.parse(JSON.stringify(line.sets)), unit = { reps: 'reps', cal: 'cal', m: 'm', min: 'min', s: 's' }[line.unit], loaded = sets.some(function (s) { return s.kg; }), warm = sets.some(function (s) { return s.warm; });
    put('[data-eyebrow]', 'Partie ' + number + ' · ' + part.type); put('h1', line.name);
    put('[data-unit]', unit); put('[data-what]', { reps: 'Reps par série', cal: 'Calories par série', min: 'Durée d’une série', s: 'Durée d’une série', m: 'Distance par série' }[line.unit]);
    put('[data-kg-unit]', 'kg' + (line.pair ? ' ×2' : ''));
    $('[data-load]').hidden = !loaded;
    // A Renfo is typed set by set; another part says its sets once, unless those saved differ.
    var bySet = part.type === 'Renfo' || !isSame(line), read1 = function () { return { v: Number($('#v').value), kg: loaded ? $('#kg').value : undefined }; };
    var fill = function () { $('#n').value = sets.length; $('#v').value = sets[0].v; $('#kg').value = sets[0].kg || ''; };
    var list = function () {
      $('[data-sets]').innerHTML = sets.map(function (s, i) {
        var n = i + 1, f = function (k, v, u, label) { return '<input class="input input-num mock-set-n" type="text" inputmode="' + (k === 'kg' ? 'decimal' : 'numeric') + '" maxlength="5" autocomplete="off" data-k="' + k + '" data-i="' + i + '" value="' + esc(v) + '" aria-label="Série ' + n + '&#160;: ' + label + '" /><span class="unit">' + u + '</span>'; };
        return '<li class="mock-set"><span class="mock-set-i num" aria-hidden="true">' + n + '</span>' + f('v', s.v, unit, unit) + (loaded ? f('kg', s.kg || '', 'kg', 'charge') : '')
          + '<button type="button" class="btn btn-ghost btn-icon btn-danger" data-drop="' + i + '" aria-label="Retirer la série ' + n + '"' + (sets.length === 1 ? ' disabled' : '') + '>' + icon('trash') + '</button>'
          + (warm ? '<label class="check mock-set-warm"><input type="checkbox" data-k="warm" data-i="' + i + '"' + (s.warm ? ' checked' : '') + ' aria-label="Série ' + n + '&#160;: échauffement" /> <span>Échauffement</span></label>' : '') + '</li>';
      }).join('');
      $('[data-more-set]').disabled = sets.length >= 20;
    };
    // The set to copy is the last one touched.
    var from = 0;
    var copy = function () { from = Math.min(from, sets.length - 1); $('[data-copy]').hidden = alike(sets, 'v') && alike(sets, 'kg'); $('[data-copy] span').textContent = 'Copier la série ' + (from + 1) + ' sur toutes'; };
    $('[data-sets]').addEventListener('focusin', function (e) { if (e.target.dataset.k) { from = Number(e.target.dataset.i); copy(); } });
    $('[data-same]').hidden = bySet; $('[data-differ]').hidden = !bySet;
    if (bySet) { list(); copy(); } else { fill(); }
    $('[data-copy]').addEventListener('click', function () { var one = { v: sets[from].v, kg: sets[from].kg }; sets.forEach(function (x) { x.v = one.v; x.kg = one.kg; }); list(); copy(); $('[data-k="v"][data-i="' + from + '"]').focus(); });
    $('[data-sets]').addEventListener('input', function (e) { var k = e.target.dataset.k; sets[e.target.dataset.i][k] = k === 'warm' ? e.target.checked : k === 'v' ? Number(e.target.value) : e.target.value; copy(); });
    $('[data-sets]').addEventListener('click', function (e) { var b = e.target.closest('[data-drop]'); if (b) { if (Number(b.dataset.drop) < from) { from -= 1; } sets.splice(Number(b.dataset.drop), 1); list(); copy(); } });
    $('[data-more-set]').addEventListener('click', function () { var l = sets[sets.length - 1]; sets.push({ v: l.v, kg: l.kg }); list(); $('[data-k="v"][data-i="' + (sets.length - 1) + '"]').focus(); });
    done(function () {
      if (!bySet) { var one = read1(); sets = same(Number($('#n').value), one.v, one.kg); }
      line.sets = sets;
    });
    return;
  }

  // --- The time of an EMOM, a rest, how many times: before wod-libre.js draws the wheels.
  var two = function (id, s) { var f = function (i, v) { var e = document.getElementById(i); e.value = v; e.setAttribute('value', v); }; f(id + '-min', Math.floor(s / 60)); f(id + '-sec', ('0' + s % 60).slice(-2)); };
  var total = function (id) { return Number(document.getElementById(id + '-min').value) * 60 + Number(document.getElementById(id + '-sec').value); };
  put('[data-eyebrow]', 'Partie ' + number + ' · ' + part.type);
  if (page === 'modifier-cas-temps') {
    two('i', part.every); $('#count').value = part.count;
    var sum = function () { put('[data-total]', clock(total('i') * Number($('#count').value))); };
    sum(); ['change', 'input', 'click', 'scrollend'].forEach(function (n) { document.addEventListener(n, function () { setTimeout(sum); }, true); }); setInterval(sum, 300);
    done(function () { part.every = total('i'); part.count = Number($('#count').value); });
  }
  if (page === 'modifier-cas-repos') { two('rest', line.rest); all('input[data-fill="rest"]').forEach(function (r) { r.checked = r.dataset.value === clock(line.rest); }); done(function () { line.rest = total('rest'); }); }
})();
