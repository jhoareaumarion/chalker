// The wheel: a column of values that scrolls under a band, for a duration (ADR 0053) or a measurement (#828, ADR 0057).
// The field named by `data-wheel` holds the value; tiles with `data-fill` fill the same field in one tap. `data-part` says
// what the column shows of it: the minutes or the seconds of a duration in seconds, or a number by tenths (74,5).
// It uses format() from session-form.js.
const fillField = (id, value) => {
  const field = document.getElementById(id);
  field.value = String(value);
  field.dispatchEvent(new Event('change', { bubbles: true }));
};

const wireWheels = (root) => {
  for (const tile of root.querySelectorAll('input[data-fill]')) tile.addEventListener('change', () => fillField(tile.dataset.fill, tile.value));
  for (const column of root.querySelectorAll('[data-wheel]')) {
    const { wheel, part, by, text: words } = column.dataset;
    const field = document.getElementById(wheel);
    // A column by tenths counts them: 745 for 74,5.
    const tenths = part === 'tenths';
    const from = Number(column.getAttribute('aria-valuemin')) * (tenths ? 10 : 1);
    const last = (Number(column.getAttribute('aria-valuemax')) * (tenths ? 10 : 1) - from) / Number(by);
    const said = (value) => (tenths ? (value / 10).toFixed(1).replace('.', ',') : String(value));
    const list = document.createElement('ul');
    list.setAttribute('role', 'presentation');
    for (let i = 0; i <= last; i += 1) {
      const item = document.createElement('li');
      item.setAttribute('aria-hidden', 'true');
      item.textContent = said(from + i * Number(by)).padStart(part === 'sec' ? 2 : 1, '0');
      list.append(item);
    }
    column.append(list);
    const height = () => list.firstChild.offsetHeight;
    const bound = (i) => Math.max(0, Math.min(last, i));
    const shown = () => {
      const value = Number(field.value.replace(',', '.'));
      return tenths ? Math.round(value * 10) : part === 'min' ? Math.floor(value / 60) : part === 'sec' ? value % 60 : value;
    };
    const index = () => bound(Math.round((shown() - from) / Number(by)));
    let painted;
    const paint = (at) => {
      painted?.classList.remove('is-on');
      painted = list.children[at];
      painted.classList.add('is-on');
    };
    // Where show() put the column: the scroll it causes is not the athlete's choice (#932).
    let drawn = null;
    let settled;
    const show = () => {
      // The field has just been set: a choice still settling would put the old one back over it.
      clearTimeout(settled);
      const at = index();
      const value = from + at * Number(by);
      paint(at);
      column.setAttribute('aria-valuenow', String(tenths ? value / 10 : value));
      column.setAttribute('aria-valuetext', format(words, said(value)));
      if (height() > 0) {
        column.scrollTop = at * height();
        drawn = column.scrollTop;
      }
    };
    const set = (at) => {
      const value = from + bound(at) * Number(by);
      if (tenths) {
        fillField(wheel, said(value));
        return;
      }
      const now = Number(field.value);
      const total = part === 'min' ? value * 60 + (now % 60) : part === 'sec' ? now - (now % 60) + value : value;
      // The bounds of a movement's duration follow the type of its part.
      const { least, most } = column.closest('.wheel').dataset;
      fillField(wheel, least ? Math.max(Number(least), Math.min(Number(most), total)) : total);
    };
    column.addEventListener('scroll', () => {
      if (height() === 0 || column.scrollTop === drawn) return;
      const at = bound(Math.round(column.scrollTop / height()));
      paint(at);
      clearTimeout(settled);
      settled = setTimeout(() => {
        // Taken back while the column was still moving: it stays empty.
        if (column.closest('[data-measure]') && field.value === '') return;
        if (height() > 0 && at !== index()) set(at);
      }, 120);
    }, { passive: true });
    list.addEventListener('click', (event) => {
      const at = [...list.children].indexOf(event.target);
      if (at >= 0) set(at);
    });
    column.addEventListener('keydown', (event) => {
      const move = { ArrowUp: 1, ArrowDown: -1, PageUp: 5, PageDown: -5 }[event.key];
      if (move) set(index() + move);
      else if (event.key === 'Home' || event.key === 'End') set(event.key === 'Home' ? 0 : last);
      else return;
      event.preventDefault();
    });
    field.addEventListener('change', () => {
      show();
      for (const tile of root.querySelectorAll(`input[data-fill="${wheel}"]`)) tile.checked = tile.value === field.value;
    });
    // Nothing is measured while the column is hidden.
    new ResizeObserver(show).observe(column);
  }
};

// An optional measurement behind a row (_MeasureRow.cshtml, #836): opening the row gives it a value, which the row then
// says, and « Retirer » takes it back. A row never opened leaves its field empty.
const wireMeasureRow = (row, field, start) => {
  const say = () => { row.querySelector('.choice-group-count').textContent = field.value ? format(row.dataset.text, field.value) : row.dataset.none; };
  row.addEventListener('toggle', () => { if (row.open && !field.value) fillField(field.id, start); });
  field.addEventListener('change', say);
  // Going back to the page, the browser gives the field its value again.
  addEventListener('pageshow', say);
  const remove = row.querySelector('[data-remove]');
  remove.hidden = false;
  remove.addEventListener('click', () => {
    field.value = '';
    say();
    row.open = false;
    row.querySelector('summary').focus();
  });
};

// A height or a weight (_Measure.cshtml): the page gives a field to type, the script puts the wheel in its place. A wheel
// always shows a value: an empty field takes the one it starts from. Before wireWheels(), which reads the field.
for (const measure of document.querySelectorAll('[data-measure]')) {
  const field = measure.querySelector('input[type="text"]');
  // A value refused was typed without the script: it stays, to be read beside its message.
  if (field.getAttribute('aria-invalid') === 'true') continue;
  const row = measure.closest('[data-measure-row]');
  if (!row) field.value ||= measure.dataset.start;
  for (const typed of measure.querySelectorAll('[data-typed]')) typed.hidden = true;
  for (const wheel of measure.querySelectorAll('[data-wheeled]')) wheel.hidden = false;
  wireWheels(measure);
  if (row) wireMeasureRow(row, field, measure.dataset.start);
}
