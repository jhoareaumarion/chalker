// Mockup only (#1386): the max of the day and the loads of the sets hold the same numbers. The max is the heaviest set;
// typed, it goes to the last set, unless the athlete types it on another one.
(function () {
  document.querySelectorAll('[data-force]').forEach(function (form) {
    var max = form.querySelector('[data-day-max]');
    var count = form.querySelector('[data-count] input');
    var list = form.querySelector('[data-loads]');
    var same = form.querySelector('[data-same]');
    // The set that the field « Max du jour » filled, null when the athlete typed every load.
    var filled = null;
    var kilos = function (input) { return parseFloat(input.value.replace(',', '.')) || 0; };
    var inputs = function () { return Array.from(list.querySelectorAll('input')); };
    var tag = function () {
      var top = Math.max.apply(null, inputs().map(kilos));
      var tagged = false;
      Array.from(list.children).reverse().forEach(function (row) {
        var on = !tagged && top > 0 && kilos(row.querySelector('input')) === top;
        tagged = tagged || on;
        row.querySelector('.tag').hidden = !on;
      });
      same.hidden = !(top > 0) || inputs().every(function (i) { return kilos(i) === top; });
      return top;
    };
    var last = function () { return list.lastElementChild.querySelector('input'); };
    max.addEventListener('input', function () {
      if (!filled) { filled = last(); }
      filled.value = max.value;
      tag();
    });
    list.addEventListener('change', function (e) {
      if (filled && e.target !== filled && kilos(e.target) >= kilos(filled)) { filled.value = ''; }
      if (e.target === filled || (filled && !filled.value)) { filled = null; }
      var top = tag();
      max.value = top ? String(top).replace('.', ',') : '';
    });
    same.addEventListener('click', function () {
      inputs().forEach(function (i) { i.value = max.value; });
      filled = null;
      tag();
    });
    form.querySelector('[data-count]').addEventListener('click', function () {
      var wanted = Number(count.value);
      var end = filled && filled === last();
      var value = end ? filled.value : '';
      if (end) { filled.value = ''; }
      while (list.children.length > wanted) { list.lastElementChild.remove(); }
      while (list.children.length < wanted) {
        var row = list.firstElementChild.cloneNode(true);
        var n = list.children.length + 1;
        row.querySelector('.set-edit-i').textContent = n;
        var input = row.querySelector('input');
        input.value = '';
        input.setAttribute('aria-label', 'Série ' + n + '\u00a0: charge');
        list.append(row);
      }
      if (end) { filled = last(); filled.value = value; }
      var top = tag();
      max.value = top ? String(top).replace('.', ',') : '';
    });
    tag();
  });
})();
