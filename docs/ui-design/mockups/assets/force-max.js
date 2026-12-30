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
    // The buttons are shown on the set being typed. A blank set starts from the one before, or from the empty bar.
    list.addEventListener('focusin', function (e) {
      if (!e.target.matches('input')) { return; }
      Array.from(list.children).forEach(function (row) { row.querySelector('.load-steps').hidden = !row.contains(e.target); });
    });
    var share = form.querySelector('[data-pct] input');
    var load = form.querySelector('[data-pct-load]');
    form.addEventListener('click', function (e) {
      var button = e.target.closest('[data-by]');
      if (button) {
        var row = button.closest('li');
        var input = row ? row.querySelector('input') : button.closest('.field').querySelector('input');
        var before = inputs().slice(0, row ? inputs().indexOf(input) : undefined).map(kilos).filter(Boolean);
        var from = kilos(input) || (row ? before.pop() : Math.max.apply(null, before.concat(0))) || 20;
        input.value = String(Math.min(500, Math.max(0, from + Number(button.dataset.by)))).replace('.', ',');
        input.dispatchEvent(new Event(row ? 'change' : 'input', { bubbles: true }));
      }
      if (e.target.closest('[data-pct]')) { follow(); }
    });
    var follow = function () {
      load.value = String(Math.round(150 * Number(share.value) / 250) * 2.5).replace('.', ',');
      form.querySelector('[data-pct-hint]').textContent = share.value + '\u00a0% de 150\u00a0kg, arrondi à 2,5\u00a0kg.';
    };
    share.addEventListener('input', follow);
    tag();
  });
})();
