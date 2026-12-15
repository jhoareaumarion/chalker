// The movement picker's live filter. It uses format() from session-form.js.

// The movement picker (#83) filters its movements while the athlete types, without a request. The server sends
// every movement with its search key in data-key and the texts in data-text-* attributes; this only hides rows,
// counts and fills in the {0}-style slots. Its own search button is hidden: Enter does nothing in the field.
const searchKey = (text) => text.normalize('NFD').replace(/\p{Mn}/gu, '').replace(/[-\s]/g, '').toLowerCase();

const filterAsYouType = (root) => {
  for (const picker of root.querySelectorAll('[data-live-filter]')) {
    const field = picker.querySelector('input[type=search]');
    const count = picker.querySelector('[data-count]');
    const clear = picker.querySelector('[data-clear]');
    const missing = picker.querySelector(`#${CSS.escape(picker.id.replace(/-pick$/, '-new'))}`);
    const add = picker.querySelector('[data-add]');
    const addLabel = picker.querySelector('[data-add-label]');
    const hiddenTicks = picker.querySelector('[data-hidden-ticks]');
    const groups = [...picker.querySelectorAll('details.choice-group')];
    const boxes = [...picker.querySelectorAll('li[data-key] input[type=checkbox]:not(:disabled)')];
    const text = picker.dataset;
    if (!field || !count) {
      continue;
    }

    picker.querySelector('[data-search]')?.setAttribute('hidden', '');
    field.parentElement.querySelector('.hint[hidden]')?.removeAttribute('hidden');
    const canAdd = add ? !add.disabled : false;

    // The add button and the hint about ticked movements the search hides follow every tick.
    const showTicks = () => {
      const ticked = boxes.filter((box) => box.checked);
      const hidden = ticked.filter((box) => box.closest('li').hidden).map((box) => box.dataset.name);
      if (addLabel) {
        addLabel.textContent = ticked.length > 0 ? format(text.textAddCount, ticked.length) : text.textAdd;
      }
      if (add) {
        add.disabled = !canAdd || ticked.length === 0;
      }
      if (hiddenTicks) {
        hiddenTicks.hidden = hidden.length === 0;
        hiddenTicks.textContent = hidden.length === 1 ? format(text.textHiddenOne, hidden[0]) : format(text.textHiddenOther, hidden.length, hidden.join(', '));
      }
    };

    // The count is a live region: it is written once typing pauses, so that a screen reader reads it once.
    let announce = null;
    const filter = () => {
      const query = field.value.trim();
      const key = searchKey(query);
      let matches = 0;
      for (const group of groups) {
        let shown = 0;
        for (const row of group.querySelectorAll('li[data-key]')) {
          row.hidden = key !== '' && !row.dataset.key.includes(key);
          shown += row.hidden ? 0 : 1;
        }
        matches += shown;
        group.hidden = key !== '' && shown === 0;
        group.open = key !== '' && shown > 0;
        const badge = group.querySelector('.choice-group-count');
        if (badge) {
          badge.textContent = key === '' ? badge.dataset.all : String(shown);
        }
      }
      if (clear) {
        clear.hidden = key === '';
      }
      if (missing) {
        missing.hidden = key === '' || matches > 0;
        const name = missing.querySelector('input[type=text]');
        if (name && !missing.hidden) {
          name.value = query.charAt(0).toUpperCase() + query.slice(1);
        }
      }
      showTicks();
      clearTimeout(announce);
      announce = setTimeout(() => {
        count.textContent = key === '' ? text.textAll
          : matches === 0 ? format(text.textNone, query)
            : matches === 1 ? format(text.textOne, text.total, query)
              : format(text.textOther, matches, text.total, query);
      }, 500);
    };

    field.addEventListener('input', filter);
    field.addEventListener('keydown', (event) => {
      if (event.key === 'Enter') {
        event.preventDefault();
      }
    });
    clear?.addEventListener('click', (event) => {
      event.preventDefault();
      field.value = '';
      filter();
      field.focus();
    });
    // Each tick takes the next number, so that the movements are added in the order they were ticked (#465).
    let ticks = 0;
    for (const box of boxes) {
      box.addEventListener('change', () => {
        if (box.checked) {
          ticks += 1;
          box.dataset.tick = String(ticks);
        } else {
          delete box.dataset.tick;
        }
        showTicks();
      });
    }
    showTicks();
  }
};
