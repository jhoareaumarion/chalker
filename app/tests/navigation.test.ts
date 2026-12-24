import { describe, expect, it } from "vitest";
import { left, opened, type Places, replaced, start, tabOf } from "../src/navigation";

const after = (...addresses: string[]) => addresses.reduce<Places>(opened, start());
const addresses = (places: Places) => places.map(({ address }) => address);

describe("back", () => {
  it("goes from any tab to Accueil, whatever was visited before", () => {
    expect(addresses(left(after("/prs", "/skills", "/profile")))).toEqual(["/"]);
  });

  it("goes from a page to the tab it was opened from, one page at a time", () => {
    const deep = after("/sessions", "/sessions/12", "/lifts/3");
    expect(addresses(left(deep))).toEqual(["/", "/sessions", "/sessions/12"]);
    expect(addresses(left(left(deep)))).toEqual(["/", "/sessions"]);
    expect(addresses(left(after("/sessions/12")))).toEqual(["/"]);
  });

  it("finds the same place, not a new one", () => {
    const tab = after("/sessions");
    expect(left(opened(tab, "/sessions/12")).at(-1)).toBe(tab.at(-1));
  });

  it("stays on Accueil", () => {
    expect(addresses(left(start()))).toEqual(["/"]);
  });
});

describe("a tab", () => {
  it("closes the pages over it, or those of the other tab", () => {
    expect(addresses(after("/profile", "/profile/time-zone", "/profile"))).toEqual(["/", "/profile"]);
    expect(addresses(after("/profile", "/profile/time-zone", "/prs"))).toEqual(["/", "/prs"]);
    expect(addresses(after("/profile", "/profile/time-zone", "/"))).toEqual(["/"]);
  });

  it("stays marked on the pages opened from it", () => {
    expect(tabOf(start())).toBe("/");
    expect(tabOf(after("/sessions/12"))).toBe("/");
    expect(tabOf(after("/profile", "/profile/time-zone"))).toBe("/profile");
  });
});

it("a second tap on the same link opens nothing more", () => {
  const places = after("/sessions/12");
  expect(opened(places, "/sessions/12")).toBe(places);
});

describe("once a form is sent", () => {
  it("closes the pages made old on top, then opens one", () => {
    const sent = replaced(after("/prs", "/lifts/a", "/prs/new/a"), (a) => a !== "/prs", "/lifts/a/saved/r");
    expect(addresses(sent)).toEqual(["/", "/prs", "/lifts/a/saved/r"]);
  });

  it("keeps the page under when it is not old", () => {
    const sent = replaced(after("/prs", "/lifts/a"), (a) => a.startsWith("/lifts/"), "/prs");
    expect(addresses(sent)).toEqual(["/", "/prs"]);
  });
});
