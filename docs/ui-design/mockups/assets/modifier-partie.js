// Mockup only (#766): keeps what is changed while a session is edited, from page to page, in this tab.
// Runs before wod-libre.js, so that the counters and the wheels start on the values put back here.
(function () {
  var page = location.pathname.split('/').pop();
  var store = {
    get: function (k) { try { return JSON.parse(sessionStorage.getItem('mix:' + k)); } catch (e) { return null; } },
    set: function (k, v) { try { sessionStorage.setItem('mix:' + k, JSON.stringify(v)); } catch (e) { /* nothing is kept */ } },
    take: function (k) { var v = store.get(k); try { sessionStorage.removeItem('mix:' + k); } catch (e) { /* nothing was kept */ } return v; },
    clear: function () { try { Object.keys(sessionStorage).forEach(function (k) { if (k.indexOf('mix:') === 0) { sessionStorage.removeItem(k); } }); } catch (e) { /* nothing was kept */ } }
  };
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var all = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var icon = function (n) { return '<svg class="icon" aria-hidden="true" focusable="false"><use href="#i-' + n + '"/></svg>'; };
  var text = function (e) { return e ? e.textContent.replace(/\u00a0/g, ' ').trim() : ''; };

  if (/^modifier-mix-(edition|partie-(?!mouvements))/.test(page)) { store.take('retour'); }
  if (page === 'modifier-mix-seance.html' || page === 'modifier-mix-enregistree.html') { store.clear(); return; }
  if (page === 'modifier-mix-score.html') { $('main form').addEventListener('submit', function () { store.set('score', true); }); return; }
  if (page === 'modifier-mix-edition.html' && store.get('score')) { location.replace('modifier-mix-edition-modifiee.html'); return; }

  // --- The session: a part changed shows its movements as they are now.
  if (/^modifier-mix-edition/.test(page)) {
    // Opening a menu closes the others (the name they share); a tap elsewhere closes it too.
    document.addEventListener('click', function (e) { all('details.line-menu[open]').forEach(function (d) { if (!d.contains(e.target)) { d.open = false; } }); });
    // Leaving asks first, only when something would be lost.
    var changed = function () {
      var notes = document.getElementById('notes');
      return /modifiee/.test(page) || notes.value !== notes.defaultValue || Object.keys(sessionStorage).some(function (k) { return k.indexOf('mix:part:') === 0; });
    };
    all('main a[href="modifier-mix-seance.html"]').forEach(function (a) {
      a.addEventListener('click', function (e) { if (changed() && !confirm('Abandonner tes modifications\u00a0? Elles ne sont pas enregistrées.')) { e.preventDefault(); } });
    });
    all('main section.card').forEach(function (card) {
      var pen = $('a[aria-label^="Modifier"]', card);
      var kept = pen && store.get('part:' + pen.getAttribute('href'));
      if (!kept) { return; }
      var from = document.createElement('div');
      from.innerHTML = kept;
      while ($('.session-head', card).nextSibling) { $('.session-head', card).nextSibling.remove(); }
      all('[data-moves]', from).forEach(function (s) {
        if (!$('[data-ligne]', s)) { return; }
        var rounds = $('input[id^="rounds"]', s);
        var title = rounds ? rounds.getAttribute('value') + ' rounds' : text($('h2', s));
        if (title) { var h = document.createElement('h3'); h.className = 'label'; h.textContent = title; card.append(h); }
        var ul = document.createElement('ul');
        ul.className = 'movement-lines';
        all('[data-ligne]', s).forEach(function (row) {
          var name = text($('.row-title', row)), said = text($('.mv-sum', row)), reps = /^(\d+) reps(?: · (.*))?$/.exec(said);
          var li = document.createElement('li'), body = document.createElement('div'), figure = $('.lift-picto', row);
          if (figure) { li.className = 'has-figure'; li.append(figure); }
          body.className = 'line-body';
          body.textContent = reps ? reps[1] + ' ' + name + (reps[2] ? ' – ' + reps[2] : '') : name + (said ? ' – ' + said : '');
          li.append(body); ul.append(li);
        });
        card.append(ul);
      });
      var tag = document.createElement('span');
      tag.className = 'tag tag-modified';
      tag.innerHTML = icon('edit').replace('"icon"', '"icon icon-sm"') + 'modifié';
      $('.session-head .part-label', card).append(' ', tag);
    });
    return;
  }

  // --- A part: its lists.
  var part = $('[data-partie]');
  if (part) {
    var put = function () {
      all('input', part).forEach(function (i) { i.setAttribute('value', i.value); });
      all('[data-rows]', part).forEach(function (list) {
        var rows = all('[data-ligne]', list);
        rows.forEach(function (r, i) { $('[data-mv="up"]', r).disabled = i === 0; $('[data-mv="down"]', r).disabled = i === rows.length - 1; });
        list.hidden = rows.length === 0;
      });
    };
    var keep = function () { put(); var copy = part.cloneNode(true); all('[data-new]', copy).forEach(function (r) { r.removeAttribute('data-new'); }); store.set('part:' + page, copy.innerHTML); };
    var kept = store.get('part:' + page);
    if (kept) { part.innerHTML = kept; }
    var done = store.take('fait');
    if (done && done.page === page) {
      if (done.duree) { $('[data-duree]', part).textContent = (/fortime/.test(page) ? 'Time cap de ' : '') + done.duree; }
      else {
        var row = done.ligne && $('[data-ligne="' + done.ligne + '"]', part);
        if (!row) {
          var section = $('[data-moves="' + done.dans + '"]', part);
          if (!section) {
            // Another block, or another lift: a copy of the last one, empty.
            var last = all('[data-moves]', part).pop(), id = 'n' + Date.now();
            section = last.cloneNode(true);
            section.dataset.moves = id;
            $('[data-rows]', section).textContent = '';
            $('h2', section).textContent = done.lift || 'Bloc ' + (all('[data-moves]', part).length + 1);
            var rounds = $('input[id^="rounds"]', section);
            if (rounds) { rounds.id = rounds.name = 'rounds-' + id; rounds.setAttribute('value', 1); rounds.value = 1; $('label', section).htmlFor = rounds.id; }
            last.after(section);
          }
          row = $('[data-ligne]', part).cloneNode(true);
          row.dataset.ligne = 'a' + Date.now();
          var old = $('.lift-picto', row);
          if (old) { old.remove(); }
          if (done.figure) { $('.mv-head', row).insertAdjacentHTML('afterbegin', done.figure); }
          if (!done.lift && !/force/.test(page)) { $('.mv-head', row).setAttribute('href', $('[data-open]', section).getAttribute('href')); }
          $('[data-rows]', section).append(row);
        }
        $('.row-title', row).textContent = done.name;
        $('.mv-sum', row).textContent = done.said.replace(/(\d) (?=reps|kg|cm|cal|m)/g, '$1\u00a0');
        all('[data-mv]', row).forEach(function (b) { b.setAttribute('aria-label', { up: 'Monter ', down: 'Descendre ', remove: 'Retirer ' }[b.dataset.mv] + done.name); });
        row.setAttribute('data-new', '');
        row.scrollIntoView({ block: 'center' });
      }
      keep();
    } else { put(); }
    $('main form').addEventListener('click', function (e) {
      var b = e.target.closest('[data-mv]');
      if (b) {
        var r = b.closest('[data-ligne]'), list = r.parentNode;
        if (b.dataset.mv === 'up' && r.previousElementSibling) { r.previousElementSibling.before(r); }
        if (b.dataset.mv === 'down' && r.nextElementSibling) { r.nextElementSibling.after(r); }
        if (b.dataset.mv === 'remove') { r.remove(); }
        keep();
        if (b.disabled) { $('[data-mv]:not(:disabled)', r).focus(); } else if (b.isConnected) { b.focus(); } else if ($('[data-mv="remove"]', list)) { $('[data-mv="remove"]', list).focus(); }
        return;
      }
      var a = e.target.closest('a');
      if (!a) { return; }
      var on = a.closest('[data-ligne]'), sec = a.closest('[data-moves]');
      store.set('ouvert', { ligne: on && on.dataset.ligne, dans: sec ? sec.dataset.moves : a.dataset.dans, lift: /force/.test(page) && sec ? text($('h2', sec)) : null, name: on && text($('.row-title', on)), said: on && text($('.mv-sum', on)) });
    });
    // The counters of the rounds change their field without an event.
    part.addEventListener('click', function (e) { if (e.target.closest('.stepper')) { setTimeout(keep); } });
    part.addEventListener('input', keep);
    return;
  }

  // --- The choice of a movement: « OK » goes back to the part, with it in its list.
  var opened = store.get('ouvert') || {};
  var picker = $('[data-picker]');
  if (picker) {
    var context = document.getElementById(location.hash.slice(1));
    if (!context || !context.dataset.list) { return; }
    var back = store.get('retour') || context.dataset.list;
    var into = opened.dans;
    picker.addEventListener('click', function (e) {
      var tile = e.target.closest('[data-group] a.pick');
      if (tile && context.id === 'force') { store.set('ouvert', { dans: into, lift: tile.dataset.name, libre: true }); }
      if (!e.target.closest('[data-add]')) { return; }
      var chosen = $('[data-chosen-list] li:last-child');
      var figure = $('svg', chosen);
      store.set('fait', { page: back, dans: into, ligne: opened.ligne, name: text($('.pick-name', chosen)), said: text($('.pick-note', chosen)), figure: figure ? figure.outerHTML : '' });
      location.href = back;
    });
    document.addEventListener('DOMContentLoaded', function () {
      if ($('[data-leave]')) { $('[data-leave]').href = back; }
      // A movement added before is opened on its figures.
      var same = opened.ligne && all('a.pick[data-name]', picker).filter(function (a) { return a.dataset.name === opened.name; })[0];
      if (!same) { opened.ligne = null; return; }
      same.click();
      var n = /^\d+(?= )/.exec(opened.said);
      if (n) { $('#n').value = n[0]; }
      $('[data-back]').addEventListener('click', function () { opened.ligne = null; });
      setTimeout(function () { $('[data-add]').textContent = 'OK'; });
    });
    return;
  }

  // --- The figures of one movement, one line of sets, or the time of the part.
  var form = $('main form');
  if (!form || !/partie-(mouvement-|emom-|force-|amrap-|fortime-|renfo-)/.test(page)) { return; }
  var loads = all('input[name="load"][type="radio"]').map(function (r) { return { radio: r, label: $('label[for="' + r.id + '"]') }; });
  var said = opened.said || '', figures = said.split(' · '), load = figures[1];
  var value = function (id, v) { var f = document.getElementById(id); if (f && v !== undefined) { f.value = v; f.setAttribute('value', v); } return f; };
  var time = /(^|-)(temps|cap)$/.test(page.replace('.html', ''));
  if (!time && opened.ligne) {
    var n = parseInt(figures[0], 10);
    ['reps', 'vol'].forEach(function (id) {
      if (document.getElementById(id) && !document.getElementById('sets')) { value(id, n); all('[data-fill="' + id + '"]').forEach(function (r) { r.checked = Number(r.dataset.value) === n; }); }
    });
    if (/emom/.test(page)) {
      var length = figures[0].split(':');
      $('h1').textContent = opened.name;
      value('len-min', length[0]); value('len-sec', length[1]);
      all('[data-fill="len"]').forEach(function (r) { r.checked = r.dataset.value === figures[0]; });
      if (!load) { loads[0].radio.closest('fieldset').hidden = true; }
      if (/cm$/.test(load)) { loads[0].radio.closest('fieldset').querySelector('legend').textContent = 'Hauteur'; loads[0].label.textContent = '50 cm'; loads[1].label.textContent = load; }
    }
    loads.forEach(function (l) { if (load && text(l.label) === load) { l.radio.checked = true; } });
    var line = /^(\d+) × (\d+)(?: à (\d+))?/.exec(opened.name || '');
    if (line && document.getElementById('sets')) { value('sets', line[1]); value('reps', line[2]); value('pct', line[3]); value('load', said.replace(' kg', '')); }
  }
  var lift = opened.lift && document.getElementById('sets');
  var free = lift && opened.lift !== 'Back squat';
  if (lift) { $('.eyebrow').textContent = 'Force · ' + opened.lift; }
  if (free) {
    // No 1RM in the mockup but for the back squat: the load is typed.
    $('main .lift-max').hidden = true; $('#load-hint').hidden = true; $('#pct').closest('.field').hidden = true;
    if (!opened.ligne) { value('load', ''); }
  }
  form.addEventListener('submit', function () {
    var f = function (id) { var e = document.getElementById(id); return e ? e.value : ''; };
    var done = { page: form.getAttribute('action'), ligne: opened.ligne, dans: opened.dans, name: opened.name };
    var picked = loads.filter(function (l) { return l.radio.checked && !l.radio.closest('fieldset').hidden && text(l.label) !== 'Autre'; })[0];
    var after = picked ? ' · ' + text(picked.label) : '';
    if (time) { done.duree = document.getElementById($('[data-wheel]').dataset.wheel).value + ' min'; }
    else if (document.getElementById('sets')) {
      done.lift = opened.lift;
      done.name = f('sets') + ' × ' + f('reps') + (free ? '' : ' à ' + f('pct') + ' %');
      done.said = f('load') ? f('load') + ' kg' : 'Sans charge';
    } else if (document.getElementById('len-min')) { done.said = Number(f('len-min')) + ':' + ('0' + Number(f('len-sec'))).slice(-2) + after; }
    else if (document.getElementById('vol')) { done.said = f('vol') + ($('#unit-1').checked ? ' m' : ' cal'); }
    else if (document.getElementById('reps')) { done.said = f('reps') + ' reps' + after; }
    else { return; }
    store.set('fait', done);
  });
})();
