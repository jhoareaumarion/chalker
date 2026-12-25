import { expect, it, vi } from "vitest";
import { brands } from "../../src/connections/brands";
import type { Connections, ConnectionsPhone } from "../../src/connections/phone";

const none: Connections = { polar: "none", withings: "none" };
const refused = (code?: string) => Promise.reject(Object.assign(new Error("secret"), { code }));

function phone(over: Partial<ConnectionsPhone> = {}) {
  const listeners = new Map<string, (given: never) => void>();
  const fake = {
    open: vi.fn(async () => none),
    connect: vi.fn(async () => ({ result: "connected" as const })),
    ask: vi.fn(async () => ({ status: 200, body: "[]" })),
    disconnect: vi.fn(async () => ({ withdrawal: "done" as const })),
    forget: vi.fn(async () => {}),
    addListener: vi.fn(async (name: string, listener: (given: never) => void) => {
      listeners.set(name, listener);
      return { remove: async () => {} };
    }),
    ...over,
  };
  const tell = (name: "changed" | "ended", given: unknown) => listeners.get(name)?.(given as never);
  return { fake: fake as typeof fake & ConnectionsPhone, tell };
}

it("says the state of each brand, as the phone tells it", async () => {
  const { fake, tell } = phone({ open: async () => ({ polar: "connected", withings: "paused" }) });
  const { connections, follow } = brands(fake);
  expect(connections.get()).toBeNull();
  await follow();
  expect(connections.get()).toEqual({ polar: "connected", withings: "paused" });

  const heard = vi.fn();
  connections.subscribe(heard);
  tell("changed", { polar: "connected", withings: "paused" }); // the same
  expect(heard).not.toHaveBeenCalled();
  tell("changed", { polar: "connected", withings: "lost" });
  expect(heard).toHaveBeenCalledTimes(1);
  expect(connections.get()?.withings).toBe("lost");
});

it("keeps what changed while the phone was answering", async () => {
  const { fake, tell } = phone({
    open: async () => {
      tell("changed", { polar: "connected", withings: "none" });
      return none;
    },
  });
  const { connections, follow } = brands(fake);
  await follow();
  expect(connections.get()?.polar).toBe("connected");
});

it("tells the ends of a connection apart, and never fails", async () => {
  for (const result of ["connected", "left", "denied"] as const) {
    expect(await brands(phone({ connect: async () => ({ result }) }).fake).connect("polar")).toEqual({ end: result });
  }
  for (const code of ["offline", "unavailable", "signed-out", "not-member", "unknown-athlete"]) {
    expect(await brands(phone({ connect: () => refused(code) }).fake).connect("polar")).toEqual({ end: code });
  }
  for (const code of [undefined, "other", "lost"]) {
    const { connect } = brands(phone({ connect: () => refused(code) }).fake);
    expect(await connect("polar")).toEqual({ end: "unavailable" });
  }
});

it("keeps the end of a connection whose page was stopped, until another one", async () => {
  const { fake, tell } = phone();
  const { connect, follow, interrupted } = brands(fake);
  await follow();
  tell("ended", { brand: "withings", problem: "not-member" });
  expect(interrupted.get()).toEqual({ brand: "withings", end: "not-member" });
  tell("ended", { brand: "polar", result: "denied" });
  expect(interrupted.get()).toEqual({ brand: "polar", end: "denied" });
  await connect("polar");
  expect(interrupted.get()).toBeNull();
});

it("gives the status and the body of a brand, whatever they are", async () => {
  const { fake } = phone({ ask: vi.fn(async () => ({ status: 429, body: "no", more: "x" })) });
  const { askBrand } = brands(fake);
  expect(await askBrand("withings", "/measure", { meastypes: "1" })).toEqual({ status: 429, body: "no" });
  expect(fake.ask).toHaveBeenCalledWith({ brand: "withings", path: "/measure", fields: { meastypes: "1" } });
  await askBrand("polar", "/v3/exercises");
  expect(fake.ask).toHaveBeenLastCalledWith({ brand: "polar", path: "/v3/exercises", fields: {} });
});

it("fails with the problem alone, never with the message of the phone", async () => {
  for (const [code, problem] of [
    ["offline", "offline"],
    ["paused", "paused"],
    ["lost", "lost"],
    ["not-connected", "not-connected"],
    ["other", "unavailable"],
    [undefined, "unavailable"],
  ] as const) {
    const { askBrand } = brands(phone({ ask: () => refused(code) }).fake);
    await expect(askBrand("polar", "/v3/exercises")).rejects.toMatchObject({
      name: "ConnectionError",
      problem,
      message: problem,
    });
  }
});

it("says whether the brand was told of a disconnection, and fails when the phone could not forget", async () => {
  const { fake } = phone({ disconnect: vi.fn(async () => ({ withdrawal: "offline" as const })) });
  expect(await brands(fake).disconnect("polar")).toBe("offline");
  expect(fake.disconnect).toHaveBeenCalledWith({ brand: "polar" });
  await expect(brands(phone({ disconnect: () => refused("unavailable") }).fake).disconnect("polar")).rejects.toThrow();
});
