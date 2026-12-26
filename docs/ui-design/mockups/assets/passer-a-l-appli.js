/* Mockup only (#1137): « ?ecran=7 » shows one screen alone, with text at 200 % (« &texte=100 » for the normal size). */
(function () {
  "use strict";
  var asked = new URLSearchParams(window.location.search);
  var item = asked.get("ecran") && document.getElementById("e-" + asked.get("ecran"));
  if (!item) {
    document.querySelectorAll("iframe[data-ecran]").forEach(function (frame) {
      frame.src = window.location.pathname.split("/").pop() + "?ecran=" + frame.dataset.ecran;
    });
    return;
  }
  // A phone makes the text larger, not the spaces: these keep their usual size.
  var root = document.documentElement;
  ["--s1", "--s2", "--s3", "--s4", "--s5", "--s6", "--s7"].forEach(function (space) {
    root.style.setProperty(space, 16 * parseFloat(getComputedStyle(root).getPropertyValue(space)) + "px");
  });
  root.style.fontSize = (asked.get("texte") || "200") + "%";
  if (parseInt(root.style.fontSize, 10) >= 150) {
    root.style.hyphens = "auto";
    root.style.hyphenateLimitChars = "9 4 3";
  }
  document.body.className = "pas-board";
  document.body.replaceChildren(document.querySelector(".sprite"), item.querySelector(".and-phone"));
})();
