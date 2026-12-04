/*
 * Mockup-only script. It is NOT part of the Chalker design and must not be
 * copied into the application.
 *
 * It does one thing: let a reviewer force the light or dark theme from the
 * gallery (index.html) without changing the system setting. The choice is
 * kept in localStorage and applied to every mockup page as a data-theme
 * attribute on <html>. Without this script the pages follow
 * prefers-color-scheme, exactly as the product will.
 */
(function () {
  "use strict";
  var KEY = "chalker-mockup-theme";
  var root = document.documentElement;

  function read() {
    try { return window.localStorage.getItem(KEY); } catch (e) { return null; }
  }
  function apply(theme) {
    if (theme === "light" || theme === "dark") {
      root.setAttribute("data-theme", theme);
    } else {
      root.removeAttribute("data-theme");
    }
  }
  function store(theme) {
    try {
      if (theme) { window.localStorage.setItem(KEY, theme); }
      else { window.localStorage.removeItem(KEY); }
    } catch (e) { /* private mode: the choice lasts for this page only */ }
  }

  apply(read());

  document.addEventListener("DOMContentLoaded", function () {
    var buttons = document.querySelectorAll("[data-mock-theme]");
    function mark() {
      var current = read() || "system";
      for (var i = 0; i < buttons.length; i++) {
        var on = buttons[i].getAttribute("data-mock-theme") === current;
        buttons[i].setAttribute("aria-pressed", on ? "true" : "false");
      }
    }
    for (var i = 0; i < buttons.length; i++) {
      buttons[i].addEventListener("click", function (event) {
        var theme = event.currentTarget.getAttribute("data-mock-theme");
        theme = theme === "system" ? null : theme;
        store(theme);
        apply(theme);
        mark();
      });
    }
    mark();
  });
}());
