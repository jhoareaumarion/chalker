// Mockup only: appli-android.html, the tabs, the back button of Android and the offer of a new version.
(function () {
  var all = function (s) { return Array.prototype.slice.call(document.querySelectorAll(s)); };
  var one = function (s) { return document.querySelector(s); };
  var app = one('[data-app]'), nav = one('.app-nav'), keys = one('.app-keys'), offline = one('[data-do="reseau"]');
  var stack, scrolls, over, from, update, returns, timer;

  function here() { return stack[stack.length - 1]; }

  function paint(focus) {
    var page = here(), run = page === 'run';
    all('[data-screen]').forEach(function (s) { s.hidden = s.dataset.screen !== page; });
    all('[data-banner]').forEach(function (b) { b.hidden = b.dataset.banner !== update; });
    all('[data-over]').forEach(function (o) { o.hidden = o.dataset.over !== over; });
    all('[data-tab]').forEach(function (t) {
      if (t.dataset.tab === stack[1] || (stack.length === 1 && t.dataset.tab === 'accueil')) { t.setAttribute('aria-current', 'page'); } else { t.removeAttribute('aria-current'); }
    });
    nav.hidden = run;
    app.inert = nav.inert = Boolean(over);
    keys.inert = over === 'android' || over === 'dehors';
    if (focus) { one('[data-screen="' + page + '"] .and-title').focus({ preventScroll: true }); }
  }
  function go(next) {
    scrolls[here()] = app.scrollTop;
    var back = next.length < stack.length;
    stack = next;
    paint(true);
    app.scrollTop = back ? scrolls[here()] || 0 : 0;
  }
  function open(name) {
    from = document.activeElement;
    over = name;
    paint(false);
    var first = one('[data-over="' + name + '"] :is(a, button)');
    if (first) { first.focus(); }
  }
  function close() {
    over = null;
    paint(false);
    if (from && from.offsetParent) { from.focus({ preventScroll: true }); } else { paint(true); }
  }

  function back() {
    if (over === 'play') { act.refuse(); return; }
    if (over) { close(); return; }
    if (here() === 'run') { open('leave'); return; }
    if (stack.length > 1) { go(stack.slice(0, -1)); return; }
    open('dehors');
  }

  function download() {
    var done = 0, bar = one('[data-progress]');
    update = 'telecharge';
    clearInterval(timer);
    function step() {
      if (offline.getAttribute('aria-pressed') === 'true') { clearInterval(timer); update = 'echec'; paint(false); return; }
      one('[data-count]').textContent = done + ' / 28 Mo';
      bar.value = done;
      bar.setAttribute('aria-label', done + ' Mo téléchargés sur 28');
      if (done === 28) { clearInterval(timer); update = 'prete'; paint(false); }
      done += 2;
    }
    timer = setInterval(step, 350);
    step();
  }

  var act = {
    update: function () { open('play'); },
    refuse: function () { over = null; act.later(); },
    accept: function () { over = null; download(); paint(true); },
    // Ready: asked again at the next opening. Offered or failed: the next day.
    later: function () { returns = update === 'prete' ? 'prete' : 'offre'; update = null; paint(true); },
    restart: function () {
      open('android');
      timer = setTimeout(function () { over = null; update = null; returns = null; stack = ['accueil']; app.scrollTop = 0; paint(true); }, 1800);
    },
    run: function () { go(['accueil', 'run']); },
    // The end of a session opens the top of Accueil, where a banner may have waited.
    fini: function () { scrolls.accueil = 0; go(['accueil']); },
    quit: function () { over = null; scrolls.accueil = 0; go(['accueil']); },
    sheet: function () { open('sheet'); },
    close: close,
    ouvrir: function () { if (returns === 'prete') { update = returns; returns = null; } close(); },
    demain: function () { if (returns) { update = returns; returns = null; } close(); },
    reseau: function () { offline.setAttribute('aria-pressed', String(offline.getAttribute('aria-pressed') !== 'true')); },
    debut: function () {
      clearInterval(timer);
      stack = ['accueil']; scrolls = {}; over = null; update = 'offre'; returns = null;
      offline.setAttribute('aria-pressed', 'false');
      app.scrollTop = 0;
      paint(false);
    }
  };

  all('[data-do]').forEach(function (b) { b.addEventListener('click', function () { act[b.dataset.do](); }); });
  all('[data-tab]').forEach(function (b) { b.addEventListener('click', function () { go(b.dataset.tab === 'accueil' ? ['accueil'] : ['accueil', b.dataset.tab]); }); });
  all('[data-open]').forEach(function (b) { b.addEventListener('click', function () { go(stack.concat(b.dataset.open)); }); });
  all('[data-back]').forEach(function (b) { b.addEventListener('click', back); });
  one('[data-key="back"]').addEventListener('click', back);
  one('[data-key="home"]').addEventListener('click', function () {
    if (over === 'play') { act.refuse(); } else if (over) { close(); }
    open('dehors');
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && over && !keys.inert) { back(); } });
  act.debut();
})();
