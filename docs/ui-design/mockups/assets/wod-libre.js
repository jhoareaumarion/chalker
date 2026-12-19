// Mockup only: the steps of a WOD Libre (ADR 0053). Counters, one-tap values, and links to the state of a choice.
(function () {
  document.querySelectorAll('.stepper[data-step]').forEach(function (s) {
    var input = s.querySelector('input');
    var move = function (by) {
      var value = (parseInt(input.value, 10) || 0) + by * Number(s.dataset.step);
      input.value = Math.min(Number(s.dataset.max), Math.max(Number(s.dataset.min), value));
    };
    s.querySelector('[data-less]').addEventListener('click', function () { move(-1); });
    s.querySelector('[data-more]').addEventListener('click', function () { move(1); });
  });
  document.querySelectorAll('input[data-fill]').forEach(function (r) {
    r.addEventListener('change', function () {
      var parts = r.dataset.value.split(':');
      var one = document.getElementById(r.dataset.fill);
      if (one) { one.value = parts[0]; return; }
      document.getElementById(r.dataset.fill + '-min').value = parts[0];
      document.getElementById(r.dataset.fill + '-sec').value = parts[1];
    });
  });
  document.querySelectorAll('input[data-href]').forEach(function (r) {
    r.addEventListener('change', function () { location.href = r.dataset.href; });
  });
  var score = function () {
    var value = function (id) { return parseInt((document.getElementById(id) || {}).value, 10) || 0; };
    document.querySelectorAll('[data-score]').forEach(function (o) {
      if (o.dataset.score === 'cap') { o.textContent = 'Cap + ' + value('f-missing'); return; }
      var extra = 0;
      if (document.getElementById('a-last-1').checked) { extra = value('a-extra'); }
      else { document.querySelectorAll('.tile-entry input').forEach(function (i) { extra += parseInt(i.value, 10) || 0; }); }
      o.textContent = value('a-rounds') + 't' + (extra ? ' + ' + extra : '');
    });
  };
  document.querySelectorAll('input[data-show]').forEach(function (r) {
    r.addEventListener('change', function () {
      document.querySelectorAll('input[name="' + r.name + '"]').forEach(function (o) { document.getElementById(o.dataset.show).hidden = !o.checked; });
      score();
    });
  });
  document.addEventListener('input', score);
  document.addEventListener('click', score);
  var buyin = document.querySelector('[data-next-off]');
  var date = document.querySelector('[data-now]');
  var past = document.querySelector('[data-past]');
  if (date && past) {
    date.addEventListener('input', function () {
      var plan = date.value > date.dataset.now;
      past.hidden = plan;
      document.querySelector('[data-later]').hidden = !plan;
      document.querySelector('h1').textContent = plan ? 'Quelle date\u202f?' : 'Date et score';
    });
  }
  var form = document.querySelector('main form');
  if (!form) { return; }
  var next = form.getAttribute('action');
  form.addEventListener('submit', function () {
    if (buyin) { form.action = buyin.checked ? next : buyin.dataset.nextOff; }
    if (date) { form.action = date.value > date.dataset.now ? 'wod-libre-resume-a-venir.html' : next; }
  });
})();
// A tap on the tiles of a card opens the card, as in the app.
document.querySelectorAll('.card-link .tiles').forEach(function (row) {
  row.addEventListener('click', function () { row.closest('.card-link').querySelector('a.stretched').click(); });
});
// The choice of movements: the tiles, then the figures of the one tapped.
(function () {
  var root = document.querySelector('[data-picker]');
  if (!root) { return; }
  var $ = function (s) { return root.querySelector(s); };
  var all = function (s) { return Array.prototype.slice.call(root.querySelectorAll(s)); };
  var plain = function (t) { return t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[-’']/g, ' '); };
  var context = document.getElementById(location.hash.slice(1));
  if (!context || !context.hasAttribute('data-context')) { context = document.getElementById(/force-1/.test(document.referrer) ? 'force' : 'amrap'); }
  var kind = context.id;
  var tiles = all('[data-group] a.pick');
  var search = $('#q');
  var current = null;
  var chosen = [];
  if (kind === 'force') { $('[data-step="tiles"] h1').textContent = 'Quel lift\u00a0?'; }
  all('[data-eyebrow-tiles], [data-eyebrow-figures]').forEach(function (e) { e.textContent = context.dataset.eyebrow; });
  $('#chosen-h').textContent = context.dataset.chosen;
  $('[data-leave]').href = kind === 'force' ? 'wod-libre-force-1-temps.html' : context.dataset.list;
  $('[data-continue]').href = context.dataset.list;

  var filter = function () {
    var words = plain(search.value).split(/\s+/).filter(Boolean);
    var shown = 0;
    all('[data-group]').forEach(function (section) {
      var any = false;
      section.querySelectorAll('a.pick').forEach(function (a) {
        var text = plain(a.dataset.name + ' ' + a.dataset.also);
        var fits = words.every(function (w) { return text.indexOf(w) >= 0; }) && (kind !== 'force' || a.hasAttribute('data-lift'));
        a.parentNode.hidden = !fits;
        any = any || fits;
        shown += fits ? 1 : 0;
      });
      section.hidden = !any;
    });
    var asked = search.value.trim();
    $('[data-groups]').hidden = asked !== '' || kind === 'force';
    $('[data-status]').hidden = !asked;
    $('[data-status]').textContent = shown === 0 ? 'Aucun mouvement ne contient «\u00a0' + asked + '\u00a0».' : shown === 1 ? '1 mouvement' : shown + ' mouvements';
    $('[data-none]').hidden = !(asked && shown === 0 && kind !== 'force');
    $('[data-create] span').textContent = 'Ajouter «\u00a0' + asked + '\u00a0» au catalogue';
    $('[data-chosen-section]').hidden = chosen.length === 0 || asked !== '';
  };
  var field = function (name, on) { $('[data-field="' + name + '"]').hidden = !on; };
  var fields = function () {
    var unit = current.count;
    var timed = kind === 'emom' || (kind === 'renfo' ? $('#mk-1').checked : unit === 's');
    var volume = !timed && (unit === 'cal' || unit === 'm');
    var alone = kind === 'amrap' && !timed && !volume && chosen.every(function (c) { return c === current; });
    field('kind', kind === 'renfo' && unit !== 'cal' && unit !== 'm');
    field('unit', volume && unit === 'cal');
    field('time', timed);
    field('max', alone);
    field('count', !timed && !(alone && $('#max').checked));
    var metres = volume && (unit === 'm' || $('#mu-1').checked);
    $('label[for="n"]').textContent = volume ? (metres ? 'Distance' : 'Calories') : 'Reps';
    $('[data-field="count"] .stepper .unit').textContent = volume ? (metres ? 'm' : 'cal') : 'reps';
    $('[data-field="count"] .stepper').dataset.step = metres ? 100 : 1;
    $('[data-field="count"] .stepper').dataset.max = metres ? 9999 : 999;
    $('#n').maxLength = 4;
    $('[data-field="count"] .seg-values').hidden = metres;
    ['barbell', 'dumbbell', 'kettlebell', 'ball', 'box'].forEach(function (l) { field('load-' + l, current.load === l); });
  };
  var show = function (step) {
    all('[data-step="tiles"], [data-step="figures"]').forEach(function (e) { e.hidden = e.dataset.step !== step; });
    window.scrollTo(0, 0);
  };
  var open = function (movement) {
    if (kind === 'force') { location.href = 'wod-libre-force-3-series.html'; return; }
    current = movement;
    $('[data-title]').textContent = movement.name;
    $('[data-figure]').innerHTML = movement.figure;
    $('[data-add]').textContent = chosen.indexOf(movement) >= 0 ? 'Enregistrer' : 'Ajouter';
    $('#max').checked = movement.max || false;
    $('#mk-' + (movement.timed === undefined ? (movement.count === 's' ? 1 : 0) : movement.timed ? 1 : 0)).checked = true;
    $('#mu-' + (movement.metres ? 1 : 0)).checked = true;
    $('#n').value = movement.n || (movement.count === 'm' ? 400 : 10);
    $('#bar').value = movement.bar || '';
    all('[data-fill="n"]').forEach(function (o) { o.checked = o.dataset.value === String($('#n').value); });
    fields();
    show('figures');
    $('[data-title]').focus();
  };
  var summary = function () {
    var parts = [];
    var on = function (name) { return !$('[data-field="' + name + '"]').hidden; };
    if (on('time')) { parts.push((parseInt($('#t-min').value, 10) || 0) + ':' + ('0' + (parseInt($('#t-sec').value, 10) || 0)).slice(-2)); }
    else if (on('count')) { parts.push($('#n').value + ' ' + $('[data-field="count"] .stepper .unit').textContent); }
    else { parts.push('Max reps'); }
    if (current.load === 'barbell') { if ($('#bar').value) { parts.push($('#bar').value + ' kg'); } }
    else if (current.load) {
      var box = $('[data-field="load-' + current.load + '"]');
      var pair = box.querySelector('[data-pair]');
      parts.push(box.querySelector('input[type="radio"]:checked').value + ' ' + box.dataset.unit + (pair && pair.checked ? ' ×2' : ''));
    }
    return parts.map(function (t) { return t.replace(/ /g, '\u00a0'); }).join(' · ');
  };
  var draw = function () {
    var list = $('[data-chosen-list]');
    list.textContent = '';
    chosen.forEach(function (c) {
      var li = document.createElement('li');
      var a = document.createElement('a');
      a.className = 'pick';
      a.href = '#choix';
      a.innerHTML = c.figure + '<span class="pick-name"></span><span class="pick-note num"></span>';
      a.querySelector('.pick-name').textContent = c.name;
      a.querySelector('.pick-note').textContent = c.said;
      a.addEventListener('click', function (e) { e.preventDefault(); open(c); });
      li.append(a);
      list.append(li);
    });
    $('[data-done]').hidden = chosen.length === 0;
  };
  tiles.forEach(function (a) {
    a.addEventListener('click', function (e) {
      e.preventDefault();
      open({ name: a.dataset.name, count: a.dataset.count, load: a.dataset.load, figure: a.querySelector('svg').outerHTML });
    });
  });
  $('[data-create]').addEventListener('click', function () {
    open({ name: search.value.trim(), count: 'reps', load: '', figure: '' });
  });
  $('[data-back]').addEventListener('click', function () { show('tiles'); });
  $('[data-add]').addEventListener('click', function () {
    current.said = summary();
    current.n = $('#n').value;
    current.bar = $('#bar').value;
    current.max = $('#max').checked;
    current.timed = $('#mk-1').checked;
    current.metres = $('#mu-1').checked;
    if (chosen.indexOf(current) < 0) { chosen.push(current); }
    search.value = '';
    draw();
    filter();
    show('tiles');
  });
  all('[data-step="figures"] input').forEach(function (i) { i.addEventListener('change', function () { if (current) { fields(); } }); });
  all('input[name="mu"]').forEach(function (i) { i.addEventListener('change', function () { $('#n').value = $('#mu-1').checked ? 400 : 10; $('#n').dispatchEvent(new Event('input', { bubbles: true })); }); });
  search.addEventListener('input', filter);
  filter();
})();
