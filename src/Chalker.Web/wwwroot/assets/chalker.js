// Chalker's one first-party script (architecture rules 3 and 4). It only makes forms react sooner: every page
// works without it, and the server checks everything again on submit. It holds no text.

// Wires up the conveniences below in a page, or in the region htmx has just put in it.
const enhance = (root) => {
  requireFilled(root);
  showTotals(root);
};

// An option with data-requires="id1 id2" can be chosen only while one of those inputs is filled, such as
// "Cap atteint" and the time cap (#32). When the inputs are emptied, the option is cleared and the option named
// by data-fallback is chosen instead.
const requireFilled = (root) => {
  for (const option of root.querySelectorAll('input[data-requires]')) {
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
};

// An <output data-total="length-id count-id"> shows an EMOM's total duration as m:ss while the athlete types
// (#33). The server computes the same value on every round trip; "-" stands for a value it cannot compute.
const showTotals = (root) => {
  for (const output of root.querySelectorAll('output[data-total]')) {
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
};

if (!window.htmx) {
  enhance(document);
} else {
  // htmx calls this for the page once loaded, then for every region it swaps in.
  htmx.onLoad(enhance);

  // A form htmx sends replaces only itself, so the page keeps its scroll position (ADR 0002). The button that
  // was pressed shows the busy state and cannot be pressed twice. After the swap the focus goes to the error
  // summary when saving was refused; otherwise to what the button acted on, named by its data-return (#80), such
  // as the part it moved or the movements of the part whose picker it closed, or else back to the same button.
  let pressed = null;

  document.addEventListener('htmx:beforeRequest', (event) => {
    const button = event.detail.requestConfig?.triggeringEvent?.submitter;
    pressed = button ? { name: button.name, value: button.value, back: button.dataset.return } : null;
    if (button) {
      button.classList.add('is-busy');
      button.disabled = true;
    }
  });

  document.addEventListener('htmx:afterSettle', (event) => {
    const region = event.detail.elt;
    if (!(region instanceof Element)) {
      return;
    }
    const summary = region.querySelector('.error-summary');
    const back = pressed?.back ? document.getElementById(pressed.back) : null;
    if (summary) {
      summary.focus();
    } else if (back) {
      // Focusing scrolls the target into view when the swap left it off screen.
      back.focus();
    } else if (pressed?.name) {
      const button = region.querySelector(`button[name="${CSS.escape(pressed.name)}"][value="${CSS.escape(pressed.value)}"]`);
      if (button && !button.disabled) {
        button.focus({ preventScroll: true });
      }
    }
    pressed = null;
  });

  // A signed-out browser gets 401 (ADR 0002): reloading the page starts the sign-in. Any other failure posts the
  // form the plain way, so that the athlete sees what the server answers.
  const fail = (event) => {
    const form = event.detail.elt;
    if (event.detail.xhr?.status === 401) {
      window.location.assign(window.location.href);
      return;
    }
    if (!(form instanceof HTMLFormElement)) {
      return;
    }
    const button = form.querySelector('button.is-busy');
    if (button?.name) {
      const field = document.createElement('input');
      field.type = 'hidden';
      field.name = button.name;
      field.value = button.value;
      form.append(field);
    }
    // submit() sends the form without the submit event, so htmx does not take it over again.
    form.submit();
  };
  document.addEventListener('htmx:responseError', fail);
  document.addEventListener('htmx:sendError', fail);
}
