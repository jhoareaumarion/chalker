// Mockup only (#1386): the heaviest load and the loads of the sets. The max has its own place, « à la série »: what is
// typed on a set never changes another one, and a load that a max or a smaller count hides comes back afterwards.
(function () {
  document.querySelectorAll('[data-force]').forEach(function (form) {
    var max = form.querySelector('[data-top]');
    var place = form.querySelector('[data-place]');
    var count = form.querySelector('[data-count] input');
    var list = form.querySelector('[data-loads]');
    var same = form.querySelector('[data-same]');
    var heavier = form.querySelector('[data-heavier]');
    var said = form.querySelector('[role="status"]');
    var kilos = function (text) { return parseFloat(String(text).replace(',', '.')) || 0; };
    var french = function (kg) { return String(kg).replace('.', ','); };
    var inputs = function () { return Array.from(list.querySelectorAll('input')); };
    // The loads without the max; `at` is the set of the max, null for the last one; `found`: a set gave the max.
    var loads = inputs().map(function (i) { return i.value; });
    var at = Number(place.value) === loads.length - 1 ? null : Number(place.value);
    var found = false;
    var size = function () { return list.children.length; };
    var top = function () { return at === null ? size() - 1 : Math.min(at, size() - 1); };
    var shown = function (i) { return i === top() ? max.value : loads[i] || ''; };

    var draw = function () {
      var before = 0;
      place.replaceChildren.apply(place, Array.from(list.children).map(function (_, i) { return new Option(i + 1, i, false, i === top()); }));
      Array.from(list.children).forEach(function (row, i) {
        var input = row.querySelector('input');
        var isTop = i === top() && kilos(max.value) > 0;
        if (input.value !== shown(i)) { input.value = shown(i); }
        row.querySelector('.tag').hidden = !isTop;
        row.querySelector('.load-steps').hidden = isTop;
        // A blank set starts from the last load above it: without one, its first load is typed.
        row.querySelectorAll('[data-by]').forEach(function (b) { b.disabled = !before && !kilos(shown(i)); });
        before = kilos(shown(i)) || before;
      });
      var others = inputs().map(function (_, i) { return i === top() ? 0 : kilos(loads[i]); });
      var most = Math.max.apply(null, others);
      heavier.hidden = !(kilos(max.value) && most > kilos(max.value));
      heavier.textContent = 'La série ' + (others.lastIndexOf(most) + 1) + ' est plus lourde (' + french(most) + '\u00a0kg).';
      same.hidden = !(kilos(max.value) && most === 0 && size() > 1);
    };
    // A set heavier than the max takes its place; the former one keeps its load.
    var type = function (i, value) {
      if (i === top()) { max.value = value; } else { loads[i] = value; }
      var best = top();
      inputs().forEach(function (_, j) { if (kilos(shown(j)) > kilos(shown(best))) { best = j; } });
      if (best !== top()) {
        loads[top()] = max.value;
        max.value = loads[best];
        at = best;
        found = true;
      }
      draw();
    };
    max.addEventListener('input', function () {
      var typed = max.value;
      // The max of a set typed first, 100 on set 1, is not the one typed here: that goes to the last set, still blank.
      if (found && at !== null && at !== size() - 1 && !loads[size() - 1]) {
        loads[at] = inputs()[at].value;
        at = null;
      }
      found = false;
      max.value = typed;
      draw();
    });
    place.addEventListener('change', function () {
      at = Number(place.value) === size() - 1 ? null : Number(place.value);
      found = false;
      draw();
    });
    list.addEventListener('change', function (e) { type(inputs().indexOf(e.target), e.target.value); });
    // One tap selects the load: typing replaces it, which undoes a tap too many.
    form.addEventListener('focusin', function (e) { if (e.target.matches('[data-top], [data-loads] input')) { e.target.select(); } });
    same.addEventListener('click', function () {
      inputs().forEach(function (_, i) { if (i !== top()) { loads[i] = max.value; } });
      draw();
    });
    form.querySelector('[data-count]').addEventListener('click', function () {
      while (size() > Number(count.value)) { list.lastElementChild.remove(); }
      while (size() < Number(count.value)) {
        var row = list.firstElementChild.cloneNode(true);
        var n = size() + 1;
        row.querySelector('.set-edit-i').textContent = n;
        row.querySelectorAll('[aria-label]').forEach(function (each) {
          each.setAttribute('aria-label', each.getAttribute('aria-label').replace(/Série \d+/, 'Série ' + n));
        });
        list.append(row);
      }
      draw();
    });
    var share = form.querySelector('[data-pct] input');
    var load = form.querySelector('[data-pct-load]');
    form.addEventListener('click', function (e) {
      var button = e.target.closest('[data-by]');
      if (button) {
        var i = Array.from(list.children).indexOf(button.closest('li'));
        var from = kilos(shown(i));
        for (var j = i - 1; !from && j >= 0; j -= 1) { from = kilos(shown(j)); }
        var made = french(Math.min(500, from + Number(button.dataset.by)));
        type(i, made);
        said.textContent = 'Série ' + (i + 1) + '\u00a0: ' + made + ' kg';
      }
      if (e.target.closest('[data-pct]')) { follow(); }
    });
    var follow = function () {
      load.value = french(Math.round(150 * Number(share.value) / 250) * 2.5);
      form.querySelector('[data-pct-hint]').textContent = share.value + '\u00a0% de 150\u00a0kg, arrondi à 2,5\u00a0kg.';
    };
    share.addEventListener('input', follow);
    // The drawn max is not among the other loads.
    loads[top()] = '';
    draw();
  });
})();
