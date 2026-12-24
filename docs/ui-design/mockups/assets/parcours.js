// Mockup only: the clickable journeys of the Android app, one screen at a time.
// data-go="screen", data-if="flag=screen flag+flag=screen" (the first that holds wins), data-set="flag" or "-flag" on the button pressed,
// data-auto="screen" on a screen that goes on by itself, data-back="screen" for the back button of Android (data-back-set: the flags it sets),
// data-when="flag+!flag flag" on what a screen shows only then (one of the groups holds),
// data-enter="flag" the flags that a screen sets when it shows.
// A tool button with data-key="lock", "fin" or "coupe" goes to the screen that data-lock (with data-lock-if), data-fin or data-coupe names.
(function () {
  var all = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var screens = all('[data-screen]'), first = screens[0].dataset.screen, on = screens[0], flags = {}, timer;

  function holds(group) {
    return group.split('+').every(function (f) { return f[0] === '!' ? !flags[f.slice(1)] : flags[f]; });
  }
  function set(names) {
    (names || '').split(' ').filter(Boolean).forEach(function (n) { flags[n.replace('-', '')] = n[0] !== '-'; });
    all('[data-flag]').forEach(function (f) { f.setAttribute('aria-pressed', String(Boolean(flags[f.dataset.flag]))); });
  }
  function target(go, when) {
    var hit = (when || '').split(' ').filter(function (w) { return w && holds(w.split('=')[0]); })[0];
    return hit ? hit.split('=')[1] : go;
  }
  function show(name) {
    clearTimeout(timer);
    screens.forEach(function (s) {
      var is = s.dataset.screen === name;
      if (is) { on = s; }
      s.hidden = !is;
      all('.and-shade', s).forEach(function (o) { o.hidden = !is; });
    });
    set(on.dataset.enter);
    all('[data-when]', on).forEach(function (o) { o.hidden = !o.dataset.when.split(' ').some(holds); });
    var title = on.querySelector('.and-shade [tabindex="-1"]') || on.querySelector('[tabindex="-1"]');
    on.querySelector('.app-view').scrollTop = 0;
    if (title) { title.focus({ preventScroll: true }); }
    if (on.dataset.auto) { timer = setTimeout(function () { show(target(on.dataset.auto, on.dataset.if)); }, 1400); }
  }
  document.addEventListener('click', function (e) {
    var b = e.target.closest('button');
    if (!b) { return; }
    if (b.dataset.flag) {
      flags[b.dataset.flag] = !flags[b.dataset.flag];
      b.setAttribute('aria-pressed', String(flags[b.dataset.flag]));
    }
    if ('restart' in b.dataset) {
      flags = {};
      all('[data-flag]').forEach(function (f) { f.setAttribute('aria-pressed', 'false'); });
      show(first);
    }
    if (b.dataset.key && on.dataset[b.dataset.key]) {
      if (b.dataset.key === 'back') { set(on.dataset.backSet); }
      show(target(on.dataset[b.dataset.key], b.dataset.key === 'lock' ? on.dataset.lockIf : ''));
    }
    if (b.dataset.go) {
      set(b.dataset.set);
      show(target(b.dataset.go, b.dataset.if));
    }
  });
})();
