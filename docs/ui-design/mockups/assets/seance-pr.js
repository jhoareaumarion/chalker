// Mockup only (#544, #528): the lift picker of a PR session and of a PR Renfo. data-locked keeps a tile greyed out (no 1RM). The app's first-party script would do the same from the
// attributes the server writes: data-gene and data-gene-mod list the lifts a tile interferes with, strongly or
// moderately (research #566), data-why says why.
(() => {
  const root = document.querySelector('[data-pr-picker]');
  if (!root) return;
  const form = root.closest('form');
  const boxes = [...root.querySelectorAll('input[name="lift"]')];
  const max = Number(root.dataset.maxPicks);

  function update() {
    const chosen = boxes.filter((b) => b.checked);
    for (const box of boxes) {
      box.disabled = box.hasAttribute('data-locked') || (!box.checked && chosen.length >= max);
      // Strong (same movement, or a movement the lift contains) before moderate (research #566).
      const names = (list) => chosen.filter((c) => c !== box && list.split(' ').includes(c.value)).map((c) => c.dataset.name);
      const strong = names(box.dataset.gene), mod = names(box.dataset.geneMod);
      const say = (verb, list) => list.length === 1 ? `${verb} ${list[0]}` : `${verb} tes ${list.length} lifts`;
      const warn = box.closest('label').querySelector('[data-warn]');
      warn.hidden = strong.length + mod.length === 0;
      warn.lastElementChild.textContent = strong.length ? say('Gêne', strong) : mod.length ? say('Peut gêner', mod) : '';
      const card = form.querySelector(`[data-chosen="${box.value}"]`);
      card.hidden = !box.checked;
      const why = JSON.parse(card.dataset.why);
      const reasons = chosen.filter((c) => c !== box && why[c.value]).map((c) => why[c.value]);
      const line = card.querySelector('[data-warn-chosen]');
      line.hidden = reasons.length === 0;
      line.lastElementChild.textContent = reasons.join('. ');
    }
    form.querySelector('[data-count]').textContent = `${chosen.length} sur ${max}`;
  }

  // The search field filters the tiles of every family by name or keyword, accents ignored; a family with no match hides.
  const fold = (text) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  const search = form.querySelector('[data-lift-filter]');
  const status = form.querySelector('#lift-q-status');
  search.addEventListener('input', () => {
    const words = fold(search.value).split(/\s+/).filter(Boolean);
    let shown = 0;
    for (const family of root.querySelectorAll('[data-family]')) {
      let any = false;
      for (const item of family.querySelectorAll('[data-keywords]')) {
        const hit = words.every((w) => fold(item.dataset.keywords).includes(w));
        item.hidden = !hit; any ||= hit; shown += hit;
      }
      family.hidden = !any;
    }
    status.textContent = words.length ? `${shown} lift${shown > 1 ? 's' : ''} sur ${boxes.length}` : `${boxes.length} lifts`;
  });

  form.addEventListener('change', (event) => {
    const input = event.target;
    if (input.dataset.beat) input.closest('[data-chosen]').querySelector('[data-beat-line]').textContent = input.dataset.beat;
    update();
  });
  // The states of a mockup page: a [data-pick] button chooses the lifts it lists.
  const states = [...document.querySelectorAll('[data-pick]')];
  for (const state of states) {
    state.addEventListener('click', () => {
      for (const other of states) other.setAttribute('aria-pressed', String(other === state));
      for (const box of boxes) box.checked = state.dataset.pick.split(' ').includes(box.value);
      update();
    });
  }
  update();
})();
