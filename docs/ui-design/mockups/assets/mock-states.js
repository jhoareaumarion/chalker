// Mockup only: shows one state of a page at a time, from its [data-state] buttons.
document.querySelectorAll('[data-state]').forEach(function (b) {
  b.addEventListener('click', function () {
    document.querySelectorAll('[data-state]').forEach(function (o) { o.setAttribute('aria-pressed', String(o === b)); });
    document.querySelectorAll('[data-panel]').forEach(function (p) { p.hidden = p.dataset.panel !== b.dataset.state; });
  });
});
