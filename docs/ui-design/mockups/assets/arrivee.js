// Mockup only: arrivee.html, one screen at a time, and the four tiles.
(function () {
  var all = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var one = function (s) { return document.querySelector(s); };
  var row = one('.arr-tiles'), back = one('[data-step="-1"]'), at = 0, from = 'nouveau';
  var tiles = all('.arr-tile', row), calm = window.matchMedia('(prefers-reduced-motion: reduce)');

  function paint(i) {
    at = i;
    all('[data-gauge] i').forEach(function (b, n) { b.classList.toggle('is-done', n <= i); });
    one('[data-count]').textContent = (i + 1) + ' / ' + tiles.length;
    one('[data-next]').textContent = i === tiles.length - 1 ? 'Commencer' : 'Suivant';
    if (i === 0 && document.activeElement === back) { one('[data-step="1"]').focus(); }
    back.hidden = i === 0;
    one('[data-skip]').hidden = i === tiles.length - 1;
  }
  row.addEventListener('scroll', function () {
    var i = Math.round(row.scrollLeft / row.clientWidth);
    if (i !== at) { paint(i); }
  });
  all('[data-step]').forEach(function (b) {
    b.addEventListener('click', function () {
      var i = at + Number(b.dataset.step);
      if (i >= tiles.length) { show('choix'); return; }
      row.scrollTo({ left: i * row.clientWidth, behavior: calm.matches ? 'auto' : 'smooth' });
    });
  });

  // « Passer » stops at the last tile, on where the data is (owner, 2026-12-23).
  one('[data-skip]').addEventListener('click', function () {
    row.scrollTo({ left: (tiles.length - 1) * row.clientWidth, behavior: 'auto' });
    paint(tiles.length - 1);
    row.focus({ preventScroll: true });
  });

  all('[name="l-sex"]').forEach(function (r) { r.addEventListener('change', function () { one('[data-sex-error]').hidden = true; }); });
  one('[data-kept]').addEventListener('change', function () { one('[data-kept-error]').hidden = true; });

  function count() {
    var on = all('[data-with]:checked'), keys = {};
    on.forEach(function (c) { c.dataset.with.split(' ').forEach(function (k) { keys[k] = true; }); });
    var total = Object.keys(keys).length, maxes = all('[data-max]').filter(function (i) { return i.value.trim(); }).length;
    one('[data-skills]').textContent = on.length ? on.length + (on.length > 1 ? ' choisis, ' : ' choisi, ') + total + ' avec leurs étapes' : 'Ajouter';
    one('[data-maxes]').textContent = maxes ? maxes + (maxes > 1 ? ' maxes' : ' max') : 'Ajouter';
    var mine = from === 'nouveau';
    one('[data-skills-end]').textContent = !mine ? 'Repris de ton carnet' : total ? total + ' acquis' : 'À ajouter dans Skills';
    one('[data-maxes-end]').textContent = !mine ? 'Repris de ton carnet' : maxes ? maxes + (maxes > 1 ? ' enregistrés' : ' enregistré') : 'À ajouter dans Haltéro';
  }

  function show(name) {
    count();
    all('[data-screen]').forEach(function (s) { s.hidden = s.dataset.screen !== name; });
    window.scrollTo(0, 0);
    var title = one('[data-screen="' + name + '"] h2');
    if (name === 'tuiles') { row.focus({ preventScroll: true }); } else { title.focus({ preventScroll: true }); }
  }
  all('[data-go]').forEach(function (b) {
    b.addEventListener('click', function () {
      if ('needsSex' in b.dataset) {
        var sex = one('[name="l-sex"]:checked');
        one('[data-sex-error]').hidden = Boolean(sex);
        if (!sex) { one('[name="l-sex"]').focus(); return; }
      }
      if ('needsKey' in b.dataset) {
        var kept = one('[data-kept]');
        one('[data-kept-error]').hidden = kept.checked;
        if (!kept.checked) { kept.focus(); return; }
      }
      if (b.dataset.go === 'niveau' && b.closest('[data-screen="choix"]')) { from = 'nouveau'; }
      if (b.dataset.from) { from = b.dataset.from; }
      if (b.dataset.backup) {
        one('[data-backup-end]').textContent = b.dataset.backup === 'on'
          ? (from === 'restaurer' ? 'Activées.' : 'Activées. La première se fait maintenant.')
          : 'Désactivées. Ton carnet est seulement sur ce téléphone.';
      }
      show(b.dataset.go === 'niveau' && from === 'site' ? 'site' : b.dataset.go);
    });
  });
})();
