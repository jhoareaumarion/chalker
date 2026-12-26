import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { reminderList } from "../../src/reminders/list";
import { texts } from "../../src/reminders/texts";
import type { Session } from "../../src/rules/session";
import { sessionReminderDue } from "../../src/rules/session-rules";
import remindersFr from "../../src/texts/reminders.fr.json";

const plan = { id: "a", performedOn: "2026-12-24", performedAt: "12:00:00" };

describe("reminderList", () => {
  it("has two reminders a plan, with the words and the pages of the site", () => {
    const { reminders, bodies, held } = reminderList([plan], null);

    expect(reminders.map(({ key, title, address }) => [key, title, address])).toEqual([
      ["a|2026-12-24|12:00:00|before", "Séance prévue à 12:00", "/sessions/a"],
      ["a|2026-12-24|12:00:00|after", "Alors, cette séance ?", "/sessions/a/edit"],
    ]);
    expect(new Set(bodies.before).size).toBe(12);
    expect(new Set(bodies.after).size).toBe(12);
    expect(held).toBeNull();
  });

  it("has none before a plan of a class booked in Peppy, which reminds of it (ADR 0072)", () => {
    expect(reminderList([{ ...plan, booked: true }], null).reminders.map(({ kind }) => kind)).toEqual(["after"]);
  });

  it("changes the keys of a plan that is moved, so that it is reminded again", () => {
    const moved = reminderList([{ ...plan, performedAt: "18:00:00" }], null).reminders.map(({ key }) => key);

    expect(reminderList([plan], null).reminders.map(({ key }) => key)).not.toEqual(expect.arrayContaining(moved));
  });

  // The windows the phone is given are those of `Session.ReminderDue`, which the comparison holds to the C#.
  it("has the windows of the rule, on each side of each limit", () => {
    const session = { isPlanned: true, remindedBeforeAt: null, remindedAfterAt: null } as Session;
    const start = Date.parse("2026-12-24T11:00:00Z");
    const { reminders } = reminderList([plan], null);
    for (const hours of [-1, 0, 1, 13]) {
      for (const offset of [-1, 0]) {
        const now = start + hours * 3_600_000 + offset;
        const due = reminders.find(({ from, until }) => now >= start + from && now < start + until)?.kind ?? null;
        expect(due, new Date(now).toISOString()).toBe(
          sessionReminderDue(session, new Date(start).toISOString(), new Date(now).toISOString()),
        );
      }
    }
  });

  it("says what the site says, but for what names its browser", () => {
    const own = ["Channel", "Push.Denied", "Push.Failed", "Push.Tested.Failed"];
    const resources = ["Sessions", "Profile"]
      .map((name) => readFileSync(`../src/Chalker.Web/Resources/${name}.fr.resx`, "utf8"))
      .join("");
    const site = new Map(
      [...resources.matchAll(/<data name="([^"]+)"[^>]*>\s*<value>([^<]*)<\/value>/g)].map(([, key, value]) => [
        key,
        value,
      ]),
    );
    for (const key of Object.keys(remindersFr) as (keyof typeof remindersFr)[]) {
      if (!own.includes(key)) expect(site.get(key), key).toBe(remindersFr[key]);
    }
    expect(texts("Reminder.Before.Title", "07:30")).toBe("Séance prévue à 07:30");
  });
});
