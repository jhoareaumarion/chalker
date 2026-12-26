import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { HomelabError } from "../../src/account/homelab";
import { welcomeNewMember } from "../../src/switch/new-member";
import { offerPutOff } from "../../src/switch/offer";
import type { Site } from "../../src/switch/site";

const none = { state: "none", switchedAt: null, deletionFrom: null };
const unknown = () => Promise.reject(new HomelabError("unknown-athlete"));

function site(ask: () => Promise<Site | null>, answer: () => Promise<{ status: number; body: string }>) {
  const told: Site[] = [];
  const post = vi.fn(answer);
  const welcome = (came = false) =>
    welcomeNewMember({ ask, told: (one) => void told.push(one) }, post, async () => came);
  return { told, post, welcome };
}

it("makes an athlete of a new member, once, and keeps what the site says", async () => {
  const { told, post, welcome } = site(unknown, async () => ({ status: 200, body: JSON.stringify({ site: none }) }));
  expect(await welcome()).toBe(true);
  expect(post.mock.calls).toEqual([["athlete", {}]]);
  expect(told).toMatchObject([{ state: "none" }]);
});

it("asks for nothing for an athlete, without an answer, or for a logbook that came from the site", async () => {
  const answer = async () => ({ status: 200, body: "{}" });
  for (const ask of [async () => null, () => Promise.reject(new HomelabError("offline"))]) {
    const { post, welcome } = site(ask, answer);
    expect(await welcome()).toBe(true);
    expect(post).not.toHaveBeenCalled();
  }
  // The account was reset on the site: it does not come back by itself.
  const { post, welcome } = site(unknown, answer);
  expect(await welcome(true)).toBe(true);
  expect(post).not.toHaveBeenCalled();
});

it("does not go on to a key whose backups would be refused", async () => {
  for (const answer of [
    async () => ({ status: 404, body: "" }),
    async () => ({ status: 200, body: "not JSON" }),
    () => Promise.reject(new HomelabError("offline")),
  ]) {
    const { told, welcome } = site(unknown, answer);
    expect(await welcome()).toBe(false);
    expect(told).toEqual([]);
  }
});

const kept = new Map<string, string>();
beforeEach(() => {
  kept.clear();
  vi.stubGlobal("localStorage", {
    getItem: (key: string) => kept.get(key) ?? null,
    setItem: (key: string, value: string) => kept.set(key, value),
    removeItem: (key: string) => kept.delete(key),
  });
});
afterEach(() => vi.unstubAllGlobals());

it("puts the offer off for 14 days", () => {
  expect(offerPutOff.is("2027-01-12")).toBe(false);
  offerPutOff.put("2027-01-12");
  expect(offerPutOff.is("2027-01-12")).toBe(true);
  expect(offerPutOff.is("2027-01-25")).toBe(true);
  expect(offerPutOff.is("2027-01-26")).toBe(false);
  expect(offerPutOff.is("2027-01-11")).toBe(false); // the clock was set back
  offerPutOff.put("2027-01-12");
  offerPutOff.forget();
  expect(offerPutOff.is("2027-01-12")).toBe(false);
});
