// Mockup only (#1026): the tabs of a session's page, and the states of the mockup.
(function () {
  var links = Array.from(document.querySelectorAll('[data-tabs] a'));
  var part = function (link) { return document.getElementById(link.hash.slice(1)); };
  var body = links[2];
  var scripted = true;
  function show(link) {
    links.forEach(function (other) {
      if (other === link) other.setAttribute('aria-current', 'true');
      else other.removeAttribute('aria-current');
      part(other).hidden = scripted ? other !== link : other.parentElement.hidden;
    });
  }
  links.forEach(function (link) {
    link.addEventListener('click', function (event) {
      if (!scripted) return;
      event.preventDefault();
      show(link);
      history.replaceState(null, '', link.hash);
      window.scrollTo(0, 0);
    });
  });
  document.querySelectorAll('[data-case]').forEach(function (button) {
    button.addEventListener('click', function () {
      document.querySelectorAll('[data-case]').forEach(function (o) { o.setAttribute('aria-pressed', String(o === button)); });
      scripted = button.dataset.case !== 'sans-script';
      body.parentElement.hidden = button.dataset.case === 'deux';
      show(scripted ? links[0] : null);
    });
  });
  show(links.find(function (link) { return link.hash === location.hash; }) || links[0]);
  // The browser jumps to the part named by the address once the page is loaded.
  window.addEventListener('load', function () { setTimeout(function () { window.scrollTo(0, 0); }); });
})();
