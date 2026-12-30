import type { PrescriptionDifference } from "./benchmark-prescription";
import { Decimal } from "./decimal";
import { metresChoiceOf } from "./metres";
import type { Movements } from "./movement";
import {
  type PartText,
  partTextBlock,
  partTextBuyIn,
  partTextGroups,
  partTextInterval,
  partTextLiftName,
  partTextLoaded,
  partTextMax,
  partTextMaxOf,
  partTextQuantityText,
  partTextRests,
  partTextSide,
} from "./part-text";
import {
  type PartLine,
  partMovementIsMaxSet,
  partMovementOrderedQuantities,
  type SessionPart,
  type StrengthPart,
  sessionPartLines,
  strengthPartLiftIds,
} from "./session";

// Pages/Sessions/MovementTiles.cs: the movements of a part as its closed card shows them.

/** The heaviest set of a tile, to be compared with the 1RM of its lift. */
export interface TileSet {
  readonly movementId: string;
  readonly reps: number;
  readonly loadKg: Decimal;
}

/** One movement of a part: its name, its sets or reps, and what it changes against a benchmark. */
export interface MovementTile<Effort> {
  readonly name: string;
  readonly scheme: string;
  /** How heavy its heaviest set is against the 1RM; null without a load or a 1RM. */
  readonly effort: Effort | null;
  /** The quantity of the line, in a part of a benchmark. */
  readonly extra: string | null;
  readonly nameChanged: boolean;
  readonly schemeChanged: boolean;
  readonly extraChanged: boolean;
  /** « par bras » or « par jambe », on a line of its own. */
  readonly side: string | null;
}

/** The names whose figures the cards of these parts draw. */
export const movementTilesNames = (parts: readonly SessionPart[], movements: Movements): readonly string[] =>
  parts.flatMap((part) =>
    part.type === "strength"
      ? strengthPartLiftIds(part).map((id) => partTextLiftName(movements, id))
      : part.movements.flatMap((m) => movements.get(m.movementId)?.name ?? []),
  );

/**
 * The tiles of a part, in the order of its movements. `effortOf` is `SetEffortView.Of` with the 1RM of the movement, and
 * null without one; `differences` are those of a part of a benchmark, null for any other.
 */
export function movementTilesOf<Effort>(
  part: SessionPart,
  movements: Movements,
  effortOf: (set: TileSet) => Effort | null,
  self: PartText,
  differences: readonly PrescriptionDifference[] | null = null,
): readonly MovementTile<Effort>[] {
  if (part.type === "strength") return strengthPartLiftIds(part).flatMap((id) => liftTile(self, part, id));

  return sessionPartLines(part)
    .filter(([first]) => movements.has(first.movementId))
    .map((sets, index) => {
      const [first] = sets;
      const [heaviest] = partTextLoaded(sets).toSorted((a, b) => b.loadKg.compare(a.loadKg) || b.reps - a.reps);
      const { movementId } = first;
      const tile = {
        ...unchanged,
        name: partTextLiftName(movements, movementId),
        scheme: schemeOf(self, part, sets, partTextLiftName(movements, movementId)),
        effort: heaviest ? effortOf({ movementId, reps: heaviest.reps, loadKg: heaviest.loadKg }) : null,
      };
      // The site gives a side to an ordinary part only; only a Renfo has one, and no benchmark is a Renfo.
      if (differences === null) return { ...tile, side: partTextSide(self, part, movements, sets) };

      // A line with reps shows its quantity after them; one without already has it in its scheme.
      const quantity = first.reps === null ? undefined : partMovementOrderedQuantities(first)[0];
      const own = new Set(differences.filter((d) => d.line === index).map((d) => d.change));
      const added = own.has("lineAdded");
      const inScheme = quantity === undefined && own.has("quantity");
      return {
        ...tile,
        extra: quantity ? partTextQuantityText(quantity.value, quantity.unit) : null,
        nameChanged: added || own.has("movement"),
        schemeChanged: added || own.has("sets") || own.has("reps") || inScheme,
        extraChanged: added || (quantity !== undefined && own.has("quantity")),
      };
    });

  function liftTile(texts: PartText, strength: StrengthPart, id: string): readonly MovementTile<Effort>[] {
    const groups = partTextGroups(texts, strength, id);
    // A failed set was not lifted, unless nothing else was done.
    const lifted = groups.some((g) => !g.failed) ? groups.filter((g) => !g.failed) : groups;
    return lifted
      .toSorted((a, b) => (b.loadKg ?? NO_LOAD).compare(a.loadKg ?? NO_LOAD) || b.reps - a.reps)
      .slice(0, 1)
      .map(({ count, reps, loadKg }) => ({
        ...unchanged,
        name: partTextLiftName(movements, id),
        scheme: `${count} × ${reps}`,
        effort: loadKg && effortOf({ movementId: id, reps, loadKg }),
      }));
  }
}

/** Under every load, for sets without one. */
const NO_LOAD = Decimal.of(-1);

const unchanged = { extra: null, nameChanged: false, schemeChanged: false, extraChanged: false, side: null };

/** What the tile says of its sets: with its buy-in, the rounds of its block, or how long it lasts in an EMOM. */
function schemeOf(self: PartText, part: SessionPart, sets: PartLine, name: string): string {
  const [first] = sets;
  const own = setsOf(sets, part.type !== "accessory" && metresChoiceOf(name) !== null);
  let scheme = own;
  if (first.isBuyIn) scheme = partTextBuyIn(self, unbroken(own));
  else {
    const max = partTextMaxOf(part, first);
    if (max) scheme = partTextMax(self, max);
    else if (partMovementIsMaxSet(part, first)) scheme = maxSetsOf(self, sets);
  }
  // "3 × 10", a line of a block done 3 times; "3 rounds" for a movement with no reps.
  const rounds = part.blockRounds?.[first.block] ?? 1;
  if (rounds > 1) scheme = scheme === "" ? partTextBlock(self, 0, rounds) : `${rounds} × ${scheme}`;
  const lasts = partTextInterval(part, first);
  if (lasts === null) return scheme;
  return scheme === "" ? lasts : `${lasts} · ${unbroken(scheme)}`;
}

/** "3 × max reps", then "12-9-8 · max"; the number of sets alone when there are too many to say each. */
function maxSetsOf({ text }: PartText, sets: PartLine): string {
  const reps = sets.map((s) => s.reps);
  if (sets.length === 1 && reps[0] === null) return text("MaxReps");
  if (reps.every((r) => r === null) || sets.length > 4) return `${sets.length} × ${text("MaxReps.Line")}`;
  const [same] = reps;
  const isSame = sets.length > 1 && reps.every((r) => r === same);
  return `${isSame ? `${sets.length} × ${same}` : reps.map((r) => r ?? "–").join("-")} · ${text("MaxReps.Done")}`;
}

const unbroken = (text: string) => text.replaceAll(" ", "\u00a0");

/**
 * "5 × 5" or "12", from the reps of the sets; with no reps, the first quantity, "400 m", with its load when `carried`;
 * for a rest, its durations.
 */
function setsOf(sets: PartLine, carried: boolean): string {
  const rests = partTextRests(sets);
  if (rests !== null) return rests;

  const reps = sets.map((s) => s.reps);
  const [same] = reps;
  if (same != null && reps.every((r) => r === same)) return sets.length > 1 ? `${sets.length} × ${same}` : `${same}`;
  if (!reps.includes(null) && sets.length <= 4) return reps.join("-");

  const [one, two, ...more] = partMovementOrderedQuantities(sets[0]);
  let shown = one ? partTextQuantityText(one.value, one.unit) : "";
  // A time with its load, or the metres of a carry: then the load.
  const beside = two?.unit === "second" || two?.unit === "minute" || (carried && two?.unit === "m");
  if (one?.unit === "kg" && beside && more.length === 0) {
    shown = `${partTextQuantityText(two.value, two.unit)} · ${one.pair ? "2×" : ""}${shown}`;
  }
  return sets.length > 1 ? `${sets.length} × ${shown}`.trimEnd() : shown;
}
