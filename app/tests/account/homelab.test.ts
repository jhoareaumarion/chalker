import { expect, it, vi } from "vitest";
import { type HomelabError, homelab } from "../../src/account/homelab";
import type { Phone, SignedIn } from "../../src/account/phone";

const base64 = (text: string) => Buffer.from(text).toString("base64");
const refused = (code: string) => Object.assign(new Error("refused"), { code });

function phone(over: Partial<Phone> = {}) {
  let changed: (signedIn: SignedIn) => void = () => {};
  const pieces = ["é", "à", "ç"].map(base64);
  const fake = {
    open: vi.fn(async () => ({})),
    signIn: vi.fn(async () => ({ result: "signed-in" as const, name: "a@exemple.fr" })),
    signOut: vi.fn(async () => {}),
    openSite: vi.fn(async () => {}),
    post: vi.fn(async () => ({ status: 200, body: "" })),
    about: vi.fn(async () => ({ app: "0.1.0", android: "15", model: "Pixel" })),
    request: vi.fn(async ({ id }: { id: number }) => ({ id, status: 200, type: "application/json" })),
    read: vi.fn(async () => {
      const piece = pieces.shift();
      return piece === undefined ? {} : { piece };
    }),
    close: vi.fn(async () => {}),
    addListener: vi.fn(async (_: string, listener: typeof changed) => {
      changed = listener;
      return { remove: async () => {} };
    }),
    ...over,
  };
  return { fake: fake as typeof fake & Phone, changed: (signedIn: SignedIn) => changed(signedIn) };
}

const problemOf = (promise: Promise<unknown>) =>
  promise.then(
    () => "none",
    (error: HomelabError) => error.problem,
  );

it("says who is signed in, as the phone tells it", async () => {
  const { fake, changed } = phone({ open: async () => ({ name: "a@exemple.fr" }) });
  const { account, open } = homelab(fake);
  expect(account.get()).toEqual({ state: "opening" });
  await open();
  expect(account.get()).toEqual({ state: "signed-in", name: "a@exemple.fr" });
  changed({});
  expect(account.get()).toEqual({ state: "signed-out" });
});

it("keeps what changed while the phone was answering", async () => {
  let answer: (signedIn: SignedIn) => void = () => {};
  const { fake, changed } = phone({
    open: () =>
      new Promise((resolve) => {
        answer = resolve;
      }),
  });
  const { account, open } = homelab(fake);
  const opened = open();
  await vi.waitFor(() => expect(fake.addListener).toHaveBeenCalled());
  await Promise.resolve();
  changed({ name: "b@exemple.fr" });
  answer({});
  await opened;
  expect(account.get()).toEqual({ state: "signed-in", name: "b@exemple.fr" });
});

it("tells the ends of a sign-in apart", async () => {
  const end = (signIn: Phone["signIn"]) => homelab(phone({ signIn }).fake).signIn();
  expect(await end(async () => ({ result: "signed-in", name: "a" }))).toEqual({ end: "signed-in" });
  expect(await end(async () => ({ result: "left" }))).toEqual({ end: "left" });
  expect(await end(async () => ({ result: "refused", name: "a" }))).toEqual({ end: "refused", name: "a" });
  expect(await end(() => Promise.reject(refused("offline")))).toEqual({ end: "offline" });
  expect(await end(() => Promise.reject(refused("unavailable")))).toEqual({ end: "unavailable" });
  expect(await end(() => Promise.reject(new Error("no code")))).toEqual({ end: "unavailable" });
});

it("reads a piece only when it is asked for, up to the end", async () => {
  const { fake } = phone();
  const answer = await homelab(fake).apiFetch("/api/v1/export");
  expect([answer.ok, answer.headers.get("content-type")]).toEqual([true, "application/json"]);
  expect(fake.read).not.toHaveBeenCalled();
  const reader = (answer.body as ReadableStream<Uint8Array>).getReader();
  expect(new TextDecoder().decode((await reader.read()).value)).toBe("é");
  await new Promise((resolve) => setTimeout(resolve, 5));
  expect(fake.read).toHaveBeenCalledTimes(1);
  await reader.read();
  await reader.read();
  expect((await reader.read()).done).toBe(true);
  expect(fake.close).not.toHaveBeenCalled(); // the phone closed it
});

it("gives the other answers of Chalker as they are", async () => {
  const { fake } = phone({ request: async ({ id }) => ({ id, status: 429, type: "application/json" }) });
  const answer = await homelab(fake).apiFetch("/api/v1/export");
  expect([answer.ok, answer.status, await answer.text()]).toEqual([false, 429, "éàç"]);
});

it.each(["offline", "signed-out", "not-member", "unknown-athlete", "unavailable"])(
  "fails with %s before and in the body",
  async (code) => {
    const before = phone({ request: () => Promise.reject(refused(code)) });
    expect(await problemOf(homelab(before.fake).apiFetch("/api/v1/me"))).toBe(code);
    const during = phone({ read: () => Promise.reject(refused(code)) });
    const answer = await homelab(during.fake).apiFetch("/api/v1/me");
    expect(await problemOf(answer.text())).toBe(code);
  },
);

it("closes the connection when it is stopped, whatever it was doing", async () => {
  const reason = new Error("stopped");
  const never = () => new Promise<never>(() => {});

  const aborted = phone();
  await expect(homelab(aborted.fake).apiFetch("/api/v1/me", { signal: AbortSignal.abort(reason) })).rejects.toBe(
    reason,
  );
  expect(aborted.fake.request).not.toHaveBeenCalled();

  const waiting = phone({ request: never });
  const first = new AbortController();
  const answer = homelab(waiting.fake).apiFetch("/api/v1/me", { signal: first.signal });
  first.abort(reason);
  await expect(answer).rejects.toBe(reason);
  expect(waiting.fake.close).toHaveBeenCalledTimes(1);

  const reading = phone({ read: never });
  const second = new AbortController();
  const text = (await homelab(reading.fake).apiFetch("/api/v1/me", { signal: second.signal })).text();
  second.abort(reason);
  await expect(text).rejects.toBe(reason);
  expect(reading.fake.close).toHaveBeenCalledTimes(1);

  const cancelled = phone();
  await (await homelab(cancelled.fake).apiFetch("/api/v1/me")).body?.cancel();
  expect(cancelled.fake.close).toHaveBeenCalledTimes(1);
});

it("posts a value as JSON, gives any answer, and says why there is none", async () => {
  const { fake } = phone({ post: vi.fn(async () => ({ status: 429, body: "{}" })) });
  await expect(homelab(fake).post("report", { title: "Essai" })).resolves.toEqual({ status: 429, body: "{}" });
  expect(fake.post).toHaveBeenCalledWith({ to: "report", body: '{"title":"Essai"}' });
  for (const code of ["offline", "signed-out", "not-member", "unavailable"]) {
    const failing = phone({ post: () => Promise.reject(refused(code)) });
    expect(await problemOf(homelab(failing.fake).post("report", {}))).toBe(code);
  }
});
