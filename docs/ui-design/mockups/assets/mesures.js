// Mockup only: an optional measurement of the onboarding (#836). Opening its row gives it a value, « Retirer » takes it back.
document.querySelectorAll('[data-measure]').forEach(function (row) {
  var fields = row.querySelectorAll('input[type="hidden"]');
  var say = function () {
    var values = Array.prototype.map.call(fields, function (f) { return f.value; });
    row.querySelector('[data-value]').textContent = row.hasAttribute('data-given') ? values.join(',') + '\u00a0' + row.dataset.measure : 'Ajouter';
    fields.forEach(function (f) { f.disabled = !row.hasAttribute('data-given'); });
  };
  row.addEventListener('toggle', function () { if (row.open) { row.setAttribute('data-given', ''); } say(); });
  // The wheel writes its value once it settles.
  row.addEventListener('scroll', function () { setTimeout(say, 200); }, true);
  row.addEventListener('keyup', say);
  row.addEventListener('click', function () { setTimeout(say, 0); });
  row.querySelector('[data-remove]').addEventListener('click', function () {
    row.removeAttribute('data-given');
    row.open = false;
    row.querySelector('summary').focus();
  });
  say();
});
