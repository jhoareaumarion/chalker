// Mockup only: the form of a new session follows its date (ADR 0052). "Now" is the form's data-now.
(function () {
  var form = document.querySelector('form[data-now]');
  var date = form.querySelector('#date');
  var typed = function () {
    return Array.prototype.some.call(form.querySelectorAll('[data-result] input'), function (i) {
      if (i.name === 'rpe' || /rpe/.test(i.id)) { return i.checked && i.value !== ''; }
      return i.type === 'text' && i.value.trim() !== '';
    });
  };
  var follow = function () {
    var ahead = date.value > form.dataset.now;
    form.querySelectorAll('[data-when]').forEach(function (e) { e.hidden = (e.dataset.when === 'ahead') !== ahead; });
    form.querySelector('[data-kept]').hidden = !(ahead && typed());
    form.action = ahead ? 'planifier-cartes.html' : form.querySelector('[name="p1-benchmark"]') ? 'benchmark-seance-page.html' : 'seance-page.html';
  };
  date.addEventListener('input', follow);
  date.addEventListener('change', follow);
  follow();
})();
