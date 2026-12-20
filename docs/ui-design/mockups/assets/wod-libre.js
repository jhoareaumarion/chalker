// The same pages while a session is edited (#766) have their own names.
var steps = /modifier-mix-partie-/.test(location.pathname) ? 'modifier-mix-partie-' : 'wod-libre-';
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
      var put = function (id, value) { var i = document.getElementById(id); i.value = value; i.dispatchEvent(new Event('change', { bubbles: true })); };
      if (document.getElementById(r.dataset.fill)) { put(r.dataset.fill, parts[0]); return; }
      put(r.dataset.fill + '-min', parts[0]);
      put(r.dataset.fill + '-sec', parts[1]);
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
// The wheels: the hidden field holds the value, the column shows it.
(function () {
  var tiles = function (id) {
    var base = id.replace(/-(min|sec)$/, '');
    var min = document.getElementById(base + '-min');
    var now = min ? Number(min.value) + ':' + document.getElementById(base + '-sec').value : document.getElementById(id).value;
    document.querySelectorAll('input[data-fill="' + base + '"]').forEach(function (r) { r.checked = r.dataset.value === now; });
  };
  document.querySelectorAll('[data-wheel]').forEach(function (col) {
    var field = document.getElementById(col.dataset.wheel);
    var from = Number(col.getAttribute('aria-valuemin'));
    var to = Number(col.getAttribute('aria-valuemax'));
    var step = Number(col.dataset.step);
    var pad = Number(col.dataset.pad);
    var unit = col.getAttribute('aria-valuetext').replace(/^[\d,]+ /, '');
    // A weight is held in tenths of a kilo (#827).
    var said = function (v) { return col.hasAttribute('data-tenths') ? (v / 10).toFixed(1).replace('.', ',') : String(v); };
    var list = document.createElement('ul');
    list.setAttribute('role', 'presentation');
    for (var v = from; v <= to; v += step) {
      var li = document.createElement('li');
      li.setAttribute('aria-hidden', 'true');
      li.textContent = said(v).padStart(pad, '0');
      list.append(li);
    }
    col.append(list);
    var height = function () { return list.firstChild.offsetHeight; };
    var index = function () { return Math.max(0, Math.min(list.children.length - 1, Math.round((Number(field.value) - from) / step))); };
    var paint = function (at) { Array.prototype.forEach.call(list.children, function (l, i) { l.classList.toggle('is-on', i === at); }); };
    var show = function () {
      var at = index();
      paint(at);
      col.setAttribute('aria-valuenow', from + at * step);
      col.setAttribute('aria-valuetext', said(from + at * step) + ' ' + unit);
      if (height()) { col.scrollTop = at * height(); }
    };
    var set = function (at) {
      at = Math.max(0, Math.min(list.children.length - 1, at));
      field.value = String(from + at * step).padStart(pad, '0');
      var wheel = col.closest('.wheel');
      if (wheel.dataset.least) {
        var id = col.dataset.wheel.replace(/-(min|sec)$/, '');
        var min = document.getElementById(id + '-min');
        var sec = document.getElementById(id + '-sec');
        var total = Number(min.value) * 60 + Number(sec.value);
        var kept = Math.max(Number(wheel.dataset.least), Math.min(Number(wheel.dataset.most), total));
        if (kept !== total) {
          min.value = Math.floor(kept / 60);
          sec.value = String(kept % 60).padStart(2, '0');
          min.dispatchEvent(new Event('change', { bubbles: true }));
          sec.dispatchEvent(new Event('change', { bubbles: true }));
        }
      }
      show();
      tiles(col.dataset.wheel);
    };
    var settled;
    col.addEventListener('scroll', function () {
      if (!height()) { return; }
      var at = Math.round(col.scrollTop / height());
      paint(at);
      clearTimeout(settled);
      settled = setTimeout(function () { if (at !== index()) { set(at); } }, 120);
    });
    list.addEventListener('click', function (e) { var at = Array.prototype.indexOf.call(list.children, e.target); if (at >= 0) { set(at); } });
    col.addEventListener('keydown', function (e) {
      var by = { ArrowUp: 1, ArrowDown: -1, PageUp: 5, PageDown: -5 }[e.key];
      if (e.key === 'Home' || e.key === 'End') { set(e.key === 'Home' ? 0 : list.children.length - 1); } else if (by) { set(index() + by); } else { return; }
      e.preventDefault();
    });
    field.addEventListener('change', show);
    new ResizeObserver(show).observe(col);
  });
  // A time typed as digits, from the right.
  document.querySelectorAll('input[data-time]').forEach(function (i) {
    var read = function () { return i.value.replace(/\D/g, '').replace(/^0+/, '').slice(0, 4); };
    var write = function (digits) { i.value = digits ? (digits.slice(0, -2) || '0') + ':' + digits.slice(-2).padStart(2, '0') : ''; i.setSelectionRange(i.value.length, i.value.length); };
    i.addEventListener('input', function () { write(read()); });
    i.addEventListener('blur', function () {
      var digits = read();
      var seconds = Number(digits.slice(-2));
      var minutes = Number(digits.slice(0, -2));
      if (seconds > 59 && minutes < 99) { write(String(minutes + 1) + String(seconds - 60).padStart(2, '0')); }
    });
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
  $('[data-leave]').href = kind === 'force' ? steps + 'force-1-temps.html' : context.dataset.list;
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
    if (kind === 'force') { location.href = steps + 'force-3-series.html'; return; }
    current = movement;
    $('[data-title]').textContent = movement.name;
    $('[data-figure]').innerHTML = movement.figure;
    $('[data-add]').textContent = chosen.indexOf(movement) >= 0 ? 'Enregistrer' : 'Ajouter';
    $('#max').checked = movement.max || false;
    $('#mk-' + (movement.timed === undefined ? (movement.count === 's' ? 1 : 0) : movement.timed ? 1 : 0)).checked = true;
    $('#mu-' + (movement.metres ? 1 : 0)).checked = true;
    $('#n').value = movement.n || (movement.count === 'm' ? 400 : 10);
    $('#bar').value = movement.bar || '';
    var time = (movement.time || '1:00').split(':');
    $('#t-min').value = time[0];
    $('#t-sec').value = time[1];
    ['#t-min', '#t-sec'].forEach(function (t) { $(t).dispatchEvent(new Event('change')); });
    all('[data-fill="t"]').forEach(function (o) { o.checked = o.dataset.value === time.join(':'); });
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
    current.time = Number($('#t-min').value) + ':' + $('#t-sec').value;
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
