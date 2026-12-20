// Mockup only (#794): the sets of a movement are added, removed and copied for real; nothing is kept.
(function () {
  var list = document.querySelector('[data-sets]'), copy = document.querySelector('[data-copy]'), from = 0;
  var rows = function () { return Array.prototype.slice.call(list.children); };
  var fields = function (row) { return row.querySelectorAll('input'); };
  var draw = function () {
    var all = rows();
    from = Math.min(from, all.length - 1);
    all.forEach(function (row, i) {
      var n = i + 1;
      row.querySelector('.mock-set-i').textContent = n;
      fields(row)[0].setAttribute('aria-label', 'Série ' + n + ' : reps');
      fields(row)[1].setAttribute('aria-label', 'Série ' + n + ' : charge');
      row.querySelector('[data-drop]').setAttribute('aria-label', 'Retirer la série ' + n);
      row.querySelector('[data-drop]').disabled = all.length === 1;
    });
    copy.hidden = all.every(function (row) { return [0, 1].every(function (f) { return fields(row)[f].value === fields(all[0])[f].value; }); });
    copy.querySelector('span').textContent = 'Copier la série ' + (from + 1) + ' sur toutes';
  };
  list.addEventListener('focusin', function (e) { if (e.target.matches('input')) { from = rows().indexOf(e.target.closest('li')); draw(); } });
  list.addEventListener('input', draw);
  list.addEventListener('click', function (e) { var b = e.target.closest('[data-drop]'); if (b) { b.closest('li').remove(); draw(); } });
  document.querySelector('[data-more-set]').addEventListener('click', function () {
    var last = list.lastElementChild, row = last.cloneNode(true);
    [0, 1].forEach(function (f) { fields(row)[f].value = fields(last)[f].value; });
    list.append(row); draw(); fields(row)[0].focus();
  });
  copy.addEventListener('click', function () { var one = fields(rows()[from]); rows().forEach(function (row) { [0, 1].forEach(function (f) { fields(row)[f].value = one[f].value; }); }); draw(); });
  draw();
})();
