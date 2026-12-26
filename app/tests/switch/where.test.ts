import { expect, it } from "vitest";
import { HomelabError } from "../../src/account/homelab";
import { siteIn } from "../../src/switch/site";
import { whereIsIt } from "../../src/switch/where";

const open = {
  state: "open",
  switchedAt: null,
  switchedWith: null,
  deletionFrom: "2027-02-11",
  deletedAt: null,
  undone: null,
  connectedApps: ["polar"],
};

function asked() {
  const given = {
    account: "athlete@exemple.fr" as string | null,
    answer: { site: open } as unknown,
    fails: false,
    kept: null as string | null,
    now: new Date("2027-01-12T10:00:00.000Z"),
    calls: 0,
  };
  const opened = () =>
    whereIsIt(
      async () => {
        given.calls++;
        if (given.fails) throw new HomelabError("offline");
        return given.answer;
      },
      () => given.account,
      {
        read: () => given.kept,
        write: (text) => {
          given.kept = text;
        },
        forget: () => {
          given.kept = null;
        },
      },
      () => given.now,
    );
  return { given, opened };
}

it("reads what the site says, in the instants of the database", () => {
  const switched = { ...open, state: "switched", switchedAt: "2027-01-12T17:21:01.1234567Z", switchedWith: "b" };
  expect(siteIn({ site: switched })).toMatchObject({ state: "switched", switchedAt: "2027-01-12T17:21:01.123Z" });
  expect(
    siteIn({ site: { ...open, undone: { at: "2027-01-13T08:00:00Z", switchedAt: "2027-01-12T17:21:01Z" } } })?.undone,
  ).toEqual({ at: "2027-01-13T08:00:00.000Z", switchedAt: "2027-01-12T17:21:01.000Z" });
  for (const other of [
    null,
    {},
    { athlete: {} },
    { site: null },
    { site: { state: "moved" } },
    { site: { ...switched, switchedAt: null } },
  ])
    expect(siteIn(other)).toBeNull();
});

it("asks once an hour, and keeps the answer for an opening without a network", async () => {
  const { given, opened } = asked();
  const where = opened();
  await where.refresh();
  await where.refresh();
  expect(given.calls).toBe(1);
  given.now = new Date("2027-01-12T11:00:00.000Z");
  given.fails = true;
  await where.refresh();
  expect(given.calls).toBe(2);
  expect(where.get()?.site.state).toBe("open");
  const later = opened();
  later.open();
  expect(later.get()?.site.deletionFrom).toBe("2027-02-11");
  // The clock went back: the answer says nothing of its age.
  given.now = new Date("2020-01-01T00:00:00.000Z");
  given.fails = false;
  await later.refresh();
  expect(given.calls).toBe(3);
});

it("never shows the answer of another account", async () => {
  const { given, opened } = asked();
  const where = opened();
  await where.refresh();
  given.account = "other@exemple.fr";
  given.fails = true;
  await where.refresh();
  expect(where.get()).toBeNull();
  const later = opened();
  later.open();
  expect(later.get()).toBeNull();
});

it("forgets", async () => {
  const { given, opened } = asked();
  const where = opened();
  await where.refresh();
  where.forget();
  expect(given.kept).toBeNull();
  expect(where.get()).toBeNull();
});
