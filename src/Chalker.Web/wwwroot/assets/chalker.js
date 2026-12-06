// Chalker's one first-party script (architecture rules 3 and 4). It only makes forms react sooner: every page
// works without it, and the server checks everything again on submit. It holds no text.

// An option with data-requires="id1 id2" can be chosen only while one of those inputs is filled, such as
// "Cap atteint" and the time cap (#32). When the inputs are emptied, the option is cleared and the option named
// by data-fallback is chosen instead.
for (const option of document.querySelectorAll('input[data-requires]')) {
  const inputs = option.dataset.requires.split(' ').map((id) => document.getElementById(id)).filter(Boolean);
  const update = () => {
    const filled = inputs.some((input) => input.value.trim() !== '');
    option.disabled = !filled;
    if (!filled && option.checked) {
      option.checked = false;
      const fallback = document.getElementById(option.dataset.fallback);
      if (fallback) {
        fallback.checked = true;
      }
    }
  };
  for (const input of inputs) {
    input.addEventListener('input', update);
  }
  update();
}

// An <output data-total="length-id count-id"> shows an EMOM's total duration as m:ss while the athlete types
// (#33). The server computes the same value on every round trip; "-" stands for a value it cannot compute.
for (const output of document.querySelectorAll('output[data-total]')) {
  const [length, count] = output.dataset.total.split(' ').map((id) => document.getElementById(id));
  if (!length || !count) {
    continue;
  }
  const whole = (input, min, max) => {
    const text = input.value.trim();
    const value = Number(text);
    return /^\d+$/.test(text) && value >= min && value <= max ? value : null;
  };
  const update = () => {
    const seconds = whole(length, 10, 600);
    const intervals = whole(count, 1, 120);
    if (seconds === null || intervals === null) {
      output.value = '-';
      return;
    }
    const total = seconds * intervals;
    output.value = `${Math.floor(total / 60)}:${String(total % 60).padStart(2, '0')}`;
  };
  length.addEventListener('input', update);
  count.addEventListener('input', update);
}
