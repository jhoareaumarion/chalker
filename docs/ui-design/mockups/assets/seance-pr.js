// Mockup only (#544): the lift picker of a PR session. The app's first-party script would do the same from the
// attributes the server writes: data-gene lists the lifts a tile interferes with (ADR 0045), data-why says why.
(() => {
  const root = document.querySelector('[data-pr-picker]');
  if (!root) return;
  const form = root.closest('form');
  const boxes = [...root.querySelectorAll('input[name="lift"]')];
  const max = Number(root.dataset.maxPicks);

  function update() {
    const chosen = boxes.filter((b) => b.checked);
    for (const box of boxes) {
      box.disabled = !box.checked && chosen.length >= max;
      const gene = box.dataset.gene.split(' ');
      const others = chosen.filter((c) => c !== box && gene.includes(c.value)).map((c) => c.dataset.name);
      const warn = box.closest('label').querySelector('[data-warn]');
      warn.hidden = others.length === 0;
      warn.lastElementChild.textContent = others.length === 1 ? `Gêne ${others[0]}` : others.length ? `Gêne tes ${others.length} lifts` : '';
      const card = form.querySelector(`[data-chosen="${box.value}"]`);
      card.hidden = !box.checked;
      const why = JSON.parse(card.dataset.why);
      const reasons = chosen.filter((c) => c !== box && why[c.value]).map((c) => why[c.value]);
      const line = card.querySelector('[data-warn-chosen]');
      line.hidden = reasons.length === 0;
      line.lastElementChild.textContent = reasons.length ? `Peut gêner ${reasons.join(', ')}` : '';
    }
    form.querySelector('[data-count]').textContent = `${chosen.length} sur ${max}`;
  }

  form.addEventListener('change', (event) => {
    const input = event.target;
    if (input.dataset.beat) input.closest('[data-chosen]').querySelector('[data-beat-line]').textContent = input.dataset.beat;
    update();
  });
  update();
})();
