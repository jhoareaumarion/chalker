// Mockup only: the count and the arrows of the « À faire » row (#1003). The count says which card is at the left edge.
document.querySelectorAll('[data-todo]').forEach(function (section) {
  var row = section.querySelector('.todo-row');
  var count = section.querySelector('[data-todo-count]');
  var arrows = section.querySelectorAll('[data-todo-step]');
  if (!row || !count) return;
  function step() { return row.firstElementChild.offsetWidth + 12; }
  function sync() {
    if (!row.offsetParent) return;
    var n = row.children.length;
    var at = Math.min(n, Math.round(row.scrollLeft / step()) + 1);
    if (row.scrollLeft >= row.scrollWidth - row.clientWidth - 1) at = n;
    count.textContent = at + ' / ' + n;
    arrows.forEach(function (a) {
      var end = a.dataset.todoStep === '1' ? at === n : at === 1;
      a.setAttribute('aria-disabled', String(end));
    });
  }
  arrows.forEach(function (a) {
    a.addEventListener('click', function () { row.scrollBy({ left: Number(a.dataset.todoStep) * step(), behavior: 'smooth' }); });
  });
  row.addEventListener('scroll', sync);
  new ResizeObserver(sync).observe(row);
  sync();
});
