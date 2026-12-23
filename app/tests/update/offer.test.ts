import { beforeEach, describe, expect, it } from "vitest";
import { ACCEPTED, INSTALL_NOT_ALLOWED, REFUSED, Status, type Version } from "../../src/update/googlePlay";
import { updateOffer } from "../../src/update/offer";

const important: Version = {
  status: 0,
  done: 0,
  total: 0,
  error: 0,
  availability: 2,
  priority: 5,
  flexible: true,
};
const progress = (status: number, more = {}) => ({ status, done: 0, total: 0, error: 0, ...more });

let day: string;
let kept: string | null;
let version: Version | Error;
let answer: number | Error;
let restarts: number;

/** Chalker opened, with Google Play in place of the variables above. */
function opened() {
  return updateOffer(
    {
      check: async () => {
        if (version instanceof Error) throw version;
        return version;
      },
      start: async () => {
        if (answer instanceof Error) throw answer;
        return { answer };
      },
      restart: async () => {
        restarts++;
      },
    },
    {
      read: () => kept,
      write: (value) => {
        kept = value;
      },
    },
    () => day,
  );
}

beforeEach(() => {
  day = "Wed Dec 23 2026";
  kept = null;
  version = important;
  answer = ACCEPTED;
  restarts = 0;
});

describe("the offer", () => {
  it("is for an important version alone", async () => {
    const offer = opened();
    expect(offer.get()).toEqual({ state: "none" });
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "offered" });
  });

  it.each([
    ["not important", { ...important, priority: 0 }],
    ["none available", { ...important, availability: 1 }],
    ["not to download while the app is used", { ...important, flexible: false }],
    ["an app installed from an APK, or no Google Play, or no network", new Error("ERROR_APP_NOT_OWNED")],
  ])("does not show: %s", async (_, given) => {
    version = given;
    const offer = opened();
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "none" });
  });

  it("comes back the day after « Plus tard », not before", async () => {
    const offer = opened();
    await offer.refresh();
    offer.later();
    expect(offer.get()).toEqual({ state: "none" });
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "none" });
    const again = opened();
    await again.refresh();
    expect(again.get()).toEqual({ state: "none" });

    day = "Thu Dec 24 2026";
    await again.refresh();
    expect(again.get()).toEqual({ state: "offered" });
  });

  it("is put off when the window of Google Play is refused", async () => {
    answer = REFUSED;
    const offer = opened();
    await offer.refresh();
    await offer.start();
    expect(offer.get()).toEqual({ state: "none" });
    expect(kept).toBe(day);
  });
});

describe("the download", () => {
  it("is followed until it is ready, then restarts only when asked", async () => {
    const offer = opened();
    await offer.refresh();
    await offer.start();
    expect(offer.get()).toEqual({ state: "downloading", done: 0, total: 0 });
    offer.progress(progress(Status.downloading, { done: 12e6, total: 28e6 }));
    expect(offer.get()).toEqual({ state: "downloading", done: 12e6, total: 28e6 });
    offer.progress(progress(Status.downloaded));
    expect(offer.get()).toEqual({ state: "ready" });
    expect(restarts).toBe(0);
    await offer.restart();
    expect(restarts).toBe(1);
  });

  it("is found again when the app is opened", async () => {
    version = { ...important, availability: 3, status: Status.downloading, done: 3e6, total: 28e6 };
    const offer = opened();
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "downloading", done: 3e6, total: 28e6 });
  });

  it("asks again to restart at the next opening, the same day", async () => {
    version = { ...important, status: Status.downloaded };
    const offer = opened();
    await offer.refresh();
    offer.later();
    expect(offer.get()).toEqual({ state: "none" });
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "ready" });
  });

  it("says why it failed, until the athlete answers", async () => {
    const offer = opened();
    await offer.refresh();
    await offer.start();
    offer.progress(progress(Status.failed, { error: -100 }));
    expect(offer.get()).toEqual({ state: "failed", network: true });
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "failed", network: true });

    await offer.start();
    offer.progress(progress(Status.failed, { error: INSTALL_NOT_ALLOWED }));
    expect(offer.get()).toEqual({ state: "failed", network: false });
    offer.later();
    await offer.refresh();
    expect(offer.get()).toEqual({ state: "none" });
  });

  it("fails too when Google Play cannot open its window", async () => {
    const offer = opened();
    await offer.refresh();
    answer = new Error("no network");
    await offer.start();
    expect(offer.get()).toEqual({ state: "failed", network: true });
    answer = Object.assign(new Error("full"), { code: String(INSTALL_NOT_ALLOWED) });
    await offer.start();
    expect(offer.get()).toEqual({ state: "failed", network: false });
    answer = 1;
    await offer.start();
    expect(offer.get()).toEqual({ state: "failed", network: true });
  });

  it("is put off when it is stopped from Google Play", async () => {
    const offer = opened();
    offer.progress(progress(Status.canceled));
    expect(offer.get()).toEqual({ state: "none" });
    expect(kept).toBe(day);
  });
});
