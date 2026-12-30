import { partFormParseNumber } from "./session-form";

// The loads of the sets of a lift while they are typed (ADR 0078, docs/ui-design/mockups/force-max-charges.html): the
// heaviest one has a field of its own, « à la série ». What is typed on a set never changes another one, and a load that
// the max or a smaller count hides comes back afterwards. The loads stay as they are typed until they are kept.

export interface ForceTyping {
  readonly by: "kg" | "percent";
  readonly max: string;
  /** The set of the max; null for the last one, whatever their number. */
  readonly at: number | null;
  /** A set gave the max, not its own field. */
  readonly found: boolean;
  /** The loads without the max, some of them beyond the number of sets. */
  readonly loads: readonly string[];
}

/** What the buttons of a set add, in kg on the bar: +2,5 is one plate of 1.25 a side. */
export const FORCE_LOAD_STEPS: readonly number[] = [2.5, 5, 10];

const MOST_KG = 500;

/** A load as a number; 0 for a blank or a wrong one. */
export const forceKilos = (load: string): number => Number(partFormParseNumber(load)?.toString() ?? 0);

const said = (kg: number) => String(kg).replace(".", ",");

/** From the loads of sets that were saved: the last of the heaviest is the max. */
export function forceTypingOf(loads: readonly string[]): ForceTyping {
  const last = loads.length - 1;
  const kilos = loads.map((load) => (load === "" ? -1 : forceKilos(load)));
  const top = kilos.lastIndexOf(Math.max(...kilos));
  const isKnown = loads.some((load) => load !== "");
  const at = isKnown && top !== last ? top : null;
  return {
    by: "kg",
    max: isKnown ? (loads[top] ?? "") : "",
    at,
    found: false,
    loads: loads.map((load, each) => (each === (at ?? last) ? "" : load)),
  };
}

/** The set of the max among `sets` of them. */
export const forceTopOf = ({ at }: ForceTyping, sets: number) => Math.min(at ?? sets - 1, sets - 1);

/** The load of each set, as it is typed. */
export function forceLoadsOf(typing: ForceTyping, sets: number): readonly string[] {
  const top = forceTopOf(typing, sets);
  return Array.from({ length: sets }, (_, at) => (at === top ? typing.max : (typing.loads[at] ?? "")));
}

const withLoadAt = (loads: readonly string[], at: number, load: string): readonly string[] =>
  Array.from({ length: Math.max(loads.length, at + 1) }, (_, each) => (each === at ? load : (loads[each] ?? "")));

/** A load being typed on a set. */
export const forceWithLoad = (typing: ForceTyping, sets: number, at: number, load: string): ForceTyping =>
  at === forceTopOf(typing, sets) ? { ...typing, max: load } : { ...typing, loads: withLoadAt(typing.loads, at, load) };

/** Once a load is typed: a set heavier than the max takes its place, and the former one keeps its load. */
export function forceSettled(typing: ForceTyping, sets: number): ForceTyping {
  const top = forceTopOf(typing, sets);
  const loads = forceLoadsOf(typing, sets);
  const best = loads.reduce((most, load, at) => (forceKilos(load) > forceKilos(loads[most] ?? "") ? at : most), top);
  if (best === top) return typing;
  const others = withLoadAt(typing.loads, top, typing.max);
  return { ...typing, max: loads[best] ?? "", at: best === sets - 1 ? null : best, found: true, loads: others };
}

/**
 * The max being typed. One that a set gave, 100 on set 1, is not the one typed here: that goes to the last set while it is
 * blank.
 */
export function forceWithMax(typing: ForceTyping, sets: number, max: string): ForceTyping {
  const { at, found, loads } = typing;
  if (!found || at === null || at >= sets - 1 || loads[sets - 1]) return { ...typing, max, found: false };
  return { ...typing, max, at: null, found: false, loads: withLoadAt(loads, at, typing.max) };
}

/** The max on another set. The load that this one had comes back when the max leaves it. */
export const forceWithPlace = (typing: ForceTyping, sets: number, at: number): ForceTyping => ({
  ...typing,
  at: at === sets - 1 ? null : at,
  found: false,
});

/** What a button starts from: the load of the set, else the last one above it; 0 when there is none. */
export function forceStartOf(loads: readonly string[], at: number): number {
  const above = loads.slice(0, at + 1).findLast((load) => forceKilos(load) > 0);
  return above === undefined ? 0 : forceKilos(above);
}

/** A set with `by` kg more, and its load. */
export function forceWithMore(typing: ForceTyping, sets: number, at: number, by: number) {
  const load = said(Math.min(MOST_KG, forceStartOf(forceLoadsOf(typing, sets), at) + by));
  return { load, typing: forceSettled(forceWithLoad(typing, sets, at, load), sets) };
}

/** Offered while the max is the only load. */
export const forceCanBeSame = (typing: ForceTyping, sets: number): boolean =>
  sets > 1 &&
  forceKilos(typing.max) > 0 &&
  forceLoadsOf(typing, sets).every((load, at) => at === forceTopOf(typing, sets) || load.trim() === "");

/** The max on every set. */
export const forceAllSame = (typing: ForceTyping, sets: number): ForceTyping => ({
  ...typing,
  loads: Array.from({ length: sets }, () => typing.max),
});

/** The set that is heavier than the max typed, from 0, with its load; null without one. */
export function forceHeavier(
  typing: ForceTyping,
  sets: number,
): { readonly set: number; readonly load: string } | null {
  if (forceKilos(typing.max) === 0) return null;
  const loads = forceLoadsOf(typing, sets);
  const most = Math.max(...loads.map(forceKilos));
  if (most <= forceKilos(typing.max)) return null;
  const set = loads.findLastIndex((load) => forceKilos(load) === most);
  return { set, load: said(most) };
}
