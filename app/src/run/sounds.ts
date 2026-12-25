// The beeps of a gym timer, as those of the site (assets/run.js), and its vibration.

import { lowerMusic } from "./musicLower";

let audio: AudioContext | undefined;

/** To call on a tap: in a browser, a sound may only start after one. */
export function unlockSounds() {
  if (typeof AudioContext === "undefined") return;
  audio ??= new AudioContext();
  if (audio.state === "suspended") void audio.resume().catch(() => {});
}

function tone(frequency: number, duration: number, delay = 0) {
  if (!audio) return;
  lowerMusic();
  const start = audio.currentTime + delay;
  const [oscillator, gain] = [audio.createOscillator(), audio.createGain()];
  // A triangle wave is softer on the ear than a square one, so it plays louder.
  oscillator.type = "triangle";
  oscillator.frequency.value = frequency;
  gain.gain.setValueAtTime(0, start);
  gain.gain.linearRampToValueAtTime(0.5, start + 0.01);
  gain.gain.setValueAtTime(0.5, start + duration - 0.02);
  gain.gain.linearRampToValueAtTime(0, start + duration);
  oscillator.connect(gain).connect(audio.destination);
  oscillator.start(start);
  oscillator.stop(start + duration);
}

export const sounds = {
  /** Ten seconds left. */
  warn() {
    tone(660, 0.12);
    tone(660, 0.12, 0.2);
  },
  /** Each second of the countdown. */
  count: () => tone(440, 0.15),
  /** What comes next starts. */
  go: () => tone(880, 0.7),
};

/** « Écouter les bips »: those of a countdown of so many seconds. */
export function hearBeeps(seconds: number) {
  unlockSounds();
  sounds.warn();
  for (let i = 1; i <= seconds; i++) setTimeout(sounds.count, 1000 * i);
  setTimeout(sounds.go, 1000 * (seconds + 1));
}

/** A timer has run out. Android asks for the permission VIBRATE. */
export const vibrate = () => void navigator.vibrate?.([200, 100, 200]);
