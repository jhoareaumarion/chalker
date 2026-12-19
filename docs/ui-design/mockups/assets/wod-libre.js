// Mockup only: the steps of a WOD Libre (ADR 0053). Counters, one-tap values, and links to the state of a choice.
(function () {
  document.querySelectorAll('.stepper[data-step]').forEach(function (s) {
    var input = s.querySelector('input');
    var move = function (by) {
      var value = (parseInt(input.value, 10) || 0) + by * Number(s.dataset.step);
      input.value = Math.min(Number(s.dataset.max), Math.max(Number(s.dataset.min), value));
    };
    s.querySelector('[data-less]').addEventListener('click', function () { move(-1); });
    s.querySelector('[data-more]').addEventListener('click', function () { move(1); });
  });
  document.querySelectorAll('input[data-fill]').forEach(function (r) {
    r.addEventListener('change', function () {
      var parts = r.dataset.value.split(':');
      var one = document.getElementById(r.dataset.fill);
      if (one) { one.value = parts[0]; return; }
      document.getElementById(r.dataset.fill + '-min').value = parts[0];
      document.getElementById(r.dataset.fill + '-sec').value = parts[1];
    });
  });
  document.querySelectorAll('input[data-href]').forEach(function (r) {
    r.addEventListener('change', function () { location.href = r.dataset.href; });
  });
  var buyin = document.querySelector('[data-next-off]');
  var date = document.querySelector('[data-now]');
  var form = document.querySelector('main form');
  if (!form) { return; }
  var next = form.getAttribute('action');
  form.addEventListener('submit', function () {
    if (buyin) { form.action = buyin.checked ? next : buyin.dataset.nextOff; }
    if (date) { form.action = date.value > date.dataset.now ? 'wod-libre-resume-a-venir.html' : next; }
  });
})();
