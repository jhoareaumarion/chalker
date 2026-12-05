/*
 * Reviewing aid, NOT part of the product. Never copy this file into the
 * application.
 *
 * It does one thing: let a reviewer force the light or dark theme from a
 * gallery page (the mockups index or the specimens index) without changing
 * the device setting. The choice is kept in localStorage and applied to
 * every mockup and specimen page as a data-theme attribute on <html>;
 * theme-preview.css gives that attribute its meaning. Without this script
 * the pages follow prefers-color-scheme, exactly as the product does.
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

  // A choice made in another page (a gallery that embeds this one in a
  // frame) is picked up where the browser reports storage changes.
  window.addEventListener("storage", function (event) {
    if (event.key === KEY || event.key === null) { apply(read()); }
  });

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
