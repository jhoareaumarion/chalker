// Mockup: the beeps of the run mode and the countdown setting of the profile, shared by both pages.
const Beeps = (() => {
  const KEY = 'mock-countdown';
  let context;
  // Browsers only let sound start after a touch, so the context is opened on the first one.
  const unlock = () => { context ??= new AudioContext(); if (context.state === 'suspended') context.resume(); };
  document.addEventListener('pointerdown', unlock);
  document.addEventListener('keydown', unlock);

  function tone(frequency, duration, delay = 0) {
    if (!context) return;
    const start = context.currentTime + delay;
    const oscillator = context.createOscillator(), gain = context.createGain();
    // A triangle wave is softer on the ear than a square one, so it plays louder.
    oscillator.type = 'triangle';
    oscillator.frequency.value = frequency;
    gain.gain.setValueAtTime(0, start);
    gain.gain.linearRampToValueAtTime(0.5, start + 0.01);
    gain.gain.setValueAtTime(0.5, start + duration - 0.02);
    gain.gain.linearRampToValueAtTime(0, start + duration);
    oscillator.connect(gain).connect(context.destination);
    oscillator.start(start);
    oscillator.stop(start + duration);
  }

  return {
    warn() { tone(660, 0.12); tone(660, 0.12, 0.2); },
    count() { tone(440, 0.15); },
    go() { tone(880, 0.7); },
    countdown: () => (localStorage.getItem(KEY) === '5' ? 5 : 3),
    choose: (seconds) => localStorage.setItem(KEY, seconds),
  };
})();

// The profile card: two radios and a button to hear the sequence.
(() => {
  const radios = document.querySelectorAll('input[name=countdown]');
  radios.forEach((radio) => {
    radio.checked = Number(radio.value) === Beeps.countdown();
    radio.addEventListener('change', () => Beeps.choose(radio.value));
  });
  document.getElementById('hear')?.addEventListener('click', () => {
    const seconds = Beeps.countdown();
    Beeps.warn();
    for (let i = 0; i < seconds; i += 1) setTimeout(Beeps.count, 1000 * (i + 1));
    setTimeout(Beeps.go, 1000 * (seconds + 1));
  });
})();
