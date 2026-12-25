import { afterEach, beforeEach, expect, it, vi } from "vitest";

const phone = vi.hoisted(() => ({ isNative: true, forBeep: vi.fn(async () => {}) }));
vi.mock("@capacitor/core", () => ({
  Capacitor: { isNativePlatform: () => phone.isNative },
  registerPlugin: () => ({ forBeep: phone.forBeep }),
}));

const param = { setValueAtTime() {}, linearRampToValueAtTime() {}, value: 0 };
const node = { connect: (next: unknown) => next, start() {}, stop() {}, frequency: param, gain: param };
class FakeAudio {
  state = "running";
  currentTime = 0;
  destination = node;
  createOscillator = () => node;
  createGain = () => node;
}

beforeEach(() => {
  vi.resetModules();
  vi.stubGlobal("AudioContext", FakeAudio);
  phone.isNative = true;
  phone.forBeep.mockReset().mockResolvedValue();
});
afterEach(() => vi.unstubAllGlobals());

for (const sound of ["warn", "count", "go"] as const) {
  it(`the music goes lower for the beep « ${sound} »`, async () => {
    const { sounds, unlockSounds } = await import("../../src/run/sounds");
    sounds[sound]();
    expect(phone.forBeep).not.toHaveBeenCalled(); // no sound may start yet
    unlockSounds();
    sounds[sound]();
    expect(phone.forBeep).toHaveBeenCalled();
  });
}

it("beeps all the same when the phone refuses, and asks nothing in a browser", async () => {
  const { sounds, unlockSounds } = await import("../../src/run/sounds");
  unlockSounds();
  phone.forBeep.mockRejectedValue(new Error("refused"));
  expect(() => sounds.go()).not.toThrow();
  phone.forBeep.mockClear();
  phone.isNative = false;
  sounds.go();
  expect(phone.forBeep).not.toHaveBeenCalled();
});
