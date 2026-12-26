import type { Day } from "../rules/days";

/** Where the logbook is, as the site says it: `site` of /api/v1/me (docs/reference/switch-to-the-app.md). */
export interface Site {
  readonly state: "open" | "switched" | "deleted" | "none";
  readonly switchedAt: string | null;
  /** The backup that the switch named: another one than ours, and the switch was made on another phone. */
  readonly switchedWith: string | null;
  /** « À partir du »: the day that a switch would give now, or that the one that was made gave. */
  readonly deletionFrom: Day | null;
  readonly deletedAt: string | null;
  /** The last switch that was undone. */
  readonly undone: { readonly at: string; readonly switchedAt: string } | null;
  readonly connectedApps: readonly string[];
}

const STATES: readonly unknown[] = ["open", "switched", "deleted", "none"] satisfies Site["state"][];

type Loose = Readonly<Record<string, unknown>>;

const isObject = (value: unknown): value is Loose => typeof value === "object" && value !== null;

/** In the form of the database: the site may give more digits. Null for what is no instant. */
const instant = (value: unknown): string | null => {
  const at = typeof value === "string" ? Date.parse(value) : Number.NaN;
  return Number.isNaN(at) ? null : new Date(at).toISOString();
};

const day = (value: unknown): Day | null =>
  typeof value === "string" && /^\d{4}-\d{2}-\d{2}$/.test(value) ? value : null;

/** The `site` of an answer; null when the site does not know the switch, or says something that is not understood. */
export function siteIn(answer: unknown): Site | null {
  const site = isObject(answer) ? answer.site : null;
  if (!isObject(site) || !STATES.includes(site.state)) return null;
  const state = site.state as Site["state"];
  const switchedAt = instant(site.switchedAt);
  if ((state === "switched" || state === "deleted") && switchedAt === null) return null;
  const undone = isObject(site.undone) ? site.undone : null;
  const [at, undoneSwitch] = [instant(undone?.at), instant(undone?.switchedAt)];
  return {
    state,
    switchedAt,
    switchedWith: typeof site.switchedWith === "string" ? site.switchedWith : null,
    deletionFrom: day(site.deletionFrom),
    deletedAt: instant(site.deletedAt),
    undone: at && undoneSwitch ? { at, switchedAt: undoneSwitch } : null,
    connectedApps: Array.isArray(site.connectedApps) ? site.connectedApps.map(String) : [],
  };
}

export const jsonIn = (text: string): unknown => {
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
};
