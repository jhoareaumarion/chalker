// Mockup only: the clickable journeys of the Android app, one screen at a time.
// data-go="screen", data-if="flag=screen flag+flag=screen" (the first that holds wins), data-set="flag" or "-flag" on the button pressed,
// data-auto="screen" on a screen that goes on by itself, data-back="screen" for the back button of Android.
// A tool button with data-key="lock", "fin" or "coupe" goes to the screen that data-lock (with data-lock-if), data-fin or data-coupe names.
(function () {
  var all = function (s, r) { return Array.prototype.slice.call((r || document).querySelectorAll(s)); };
  var screens = all('[data-screen]'), first = screens[0].dataset.screen, on = screens[0], flags = {}, timer;

  function target(go, when) {
    var hit = (when || '').split(' ').filter(function (w) {
      return w && w.split('=')[0].split('+').every(function (f) { return flags[f]; });
    })[0];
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
    if (b.dataset.key && on.dataset[b.dataset.key]) { show(target(on.dataset[b.dataset.key], b.dataset.key === 'lock' ? on.dataset.lockIf : '')); }
    if (b.dataset.go) {
      if (b.dataset.set) { flags[b.dataset.set.replace('-', '')] = b.dataset.set[0] !== '-'; }
      show(target(b.dataset.go, b.dataset.if));
    }
  });
})();
