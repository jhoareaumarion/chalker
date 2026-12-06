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
