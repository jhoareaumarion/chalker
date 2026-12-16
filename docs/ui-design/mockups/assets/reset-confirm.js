// Mockup only (#553): the delete button of the reset dialog turns on when the typed word is the one shown.
// In the product the first-party script does the same, and the server checks the word again.
(function () {
  var input = document.getElementById('reset-word');
  var submit = document.getElementById('reset-submit');
  if (!input || !submit) return;
  var check = function () { submit.disabled = input.value.trim().toUpperCase() !== 'EFFACER'; };
  input.addEventListener('input', check);
  check();
})();
