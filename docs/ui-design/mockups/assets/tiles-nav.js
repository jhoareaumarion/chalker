// Mockup only: the arrows of a row of movement tiles, shown when the row does not fit (as movement tiles in the app).
document.querySelectorAll('.tiles-nav').forEach(function (nav) {
  var row = nav.querySelector('.tiles');
  var arrows = nav.querySelectorAll('.picker-arrow');
  function show() {
    if (!row.offsetParent) return;
    arrows.forEach(function (a) { a.hidden = true; });
    var fits = row.scrollWidth <= row.clientWidth;
    arrows.forEach(function (a) {
      a.hidden = fits;
      var end = a.dataset.step === '1' ? row.scrollLeft + row.clientWidth >= row.scrollWidth - 1 : row.scrollLeft <= 0;
      a.setAttribute('aria-disabled', String(end));
    });
  }
  arrows.forEach(function (a) {
    a.addEventListener('click', function () { row.scrollLeft += Number(a.dataset.step) * (row.firstElementChild.offsetWidth + 8); show(); });
  });
  new ResizeObserver(show).observe(nav);
  row.addEventListener('scroll', show);
});
