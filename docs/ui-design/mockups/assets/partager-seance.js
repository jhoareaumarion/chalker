// Mockup only (#999): the share button really copies the text of the session, then shows state B;
// when the clipboard refuses, state C with the text selected.
document.querySelectorAll('[data-share]').forEach(function (b) {
  b.addEventListener('click', function () {
    var text = document.getElementById(b.dataset.share);
    function show(state) { document.querySelector('[data-state="' + state + '"]').click(); }
    function refuse() { show('refus'); text.focus(); text.select(); }
    if (!navigator.clipboard) { refuse(); return; }
    navigator.clipboard.writeText(text.value).then(function () {
      show('copiee');
      setTimeout(function () { if (!document.querySelector('[data-panel="copiee"]').hidden) show('faite'); }, 4000);
    }, refuse);
  });
});
// State E (#1023): the score band asks for the RPE instead of showing it.
document.querySelectorAll('[data-state]').forEach(function (b) {
  b.addEventListener('click', function () {
    document.querySelectorAll('[data-rpe]').forEach(function (c) { c.hidden = (c.dataset.rpe === 'ask') !== (b.dataset.state === 'sans-rpe'); });
  });
});
