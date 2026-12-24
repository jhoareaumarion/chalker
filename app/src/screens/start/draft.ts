import type { Sex } from "../../rules/sex";

/** In the order they are offered. */
export const SEXES: readonly Sex[] = ["men", "women"];

// Where the first arrival is, and what was given. It is not in the database, which holds nothing until the arrival ends:
// a phone with data has been through it. localStorage is in the data of the app, erased with it.

const KEY = "arrival";

const SCREENS = ["tiles", "choice", "level", "skills", "maxes", "backups"] as const;

export type ArrivalScreen = (typeof SCREENS)[number];

export interface Arrival {
  readonly screen: ArrivalScreen;
  /** The tile on screen, from 0. */
  readonly tile: number;
  readonly sex: Sex | null;
  /** The keys of the skills ticked. */
  readonly skills: readonly string[];
  /** The loads as typed, by the name of the lift. */
  readonly maxes: Readonly<Record<string, string>>;
}

const begun: Arrival = { screen: "tiles", tile: 0, sex: null, skills: [], maxes: {} };

/** Where it was left; the beginning when nothing was kept, or something that cannot be read. */
export function readArrival(): Arrival {
  try {
    const kept = JSON.parse(localStorage.getItem(KEY) ?? "null") as Partial<Arrival> | null;
    return {
      screen: SCREENS.find((screen) => screen === kept?.screen) ?? begun.screen,
      tile: Number.isInteger(kept?.tile) ? Number(kept?.tile) : begun.tile,
      sex: SEXES.find((sex) => sex === kept?.sex) ?? begun.sex,
      skills: Array.isArray(kept?.skills) ? kept.skills.filter((key) => typeof key === "string") : begun.skills,
      maxes: Object.fromEntries(Object.entries(kept?.maxes ?? {}).filter(([, load]) => typeof load === "string")),
    };
  } catch {
    return begun;
  }
}

export const keepArrival = (arrival: Arrival) => localStorage.setItem(KEY, JSON.stringify(arrival));

export const forgetArrival = () => localStorage.removeItem(KEY);
