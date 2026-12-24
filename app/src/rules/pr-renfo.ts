import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { type Interference, liftInterferenceBetween } from "./lift-interference";
import { type LiftStartMax, liftStartOf } from "./lift-start";
import type { Movement } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { MOVEMENT_CATALOGUE_FAMILIES } from "./movement-catalogue-rules";
import {
  type LiftSign,
  type PickedLift,
  prRenfoLifts,
  prRenfoSharePercent,
  prRenfoSign,
  prSessionNote,
} from "./pr-session";
import { renfoPlannerChooseLifts } from "./renfo-planner-rules";
import type { RepMaxRecord } from "./rep-max-record";
import type { Sex } from "./sex";

// Pages/Prs/Renfo.cshtml.cs: the picker of the lifts of a Renfo that raises their PR (ADR 0046).

export interface PrRenfoData {
  readonly catalogue: MovementCatalogue;
  readonly movements: readonly Movement[];
  readonly records: readonly RepMaxRecord[];
  readonly today: Day;
  readonly sex: Sex | null;
}

/** What a tile says of its lift: its PR and the reps of it, else what the Renfo starts from. */
export interface LiftNote {
  readonly sign: LiftSign;
  readonly loadKg: Decimal;
  readonly reps: number;
}

/** What the card of a chosen lift says of the 1RM the Renfo starts from. */
export type LiftMaxLine =
  | { readonly from: "start" }
  | { readonly from: "lift"; readonly lift: string }
  | { readonly from: "record"; readonly performedOn: Day }
  | { readonly from: "reps"; readonly reps: number };

export interface LiftTile extends PickedLift {
  readonly note: LiftNote;
  readonly max: LiftStartMax;
  /** The load shown, and the share of it that the Renfo loads, in %. */
  readonly line: LiftMaxLine & { readonly loadKg: Decimal; readonly sharePercent: number };
  /** The other lifts of the picker that it interferes with. */
  readonly interferences: readonly { readonly movementId: string; readonly interference: Interference }[];
}

/** The lifts of the picker, by family; a family without one is left out. */
export function prRenfoFamilies(
  data: PrRenfoData,
): readonly { readonly family: string; readonly tiles: readonly LiftTile[] }[] {
  const { catalogue, records, today, sex } = data;
  const lifts = data.movements.filter((m) => m.isLift);
  const offered = prRenfoLifts(lifts, catalogue);
  const tile = ({ seed, movement }: PickedLift): LiftTile => {
    const max = liftStartOf(movement, lifts, records, catalogue, today, sex);
    if (!max) throw new RangeError(`"${movement.name}" has nothing to start from`);
    return {
      seed,
      movement,
      note: prRenfoNote(data, movement, max),
      max,
      line: {
        ...prRenfoMaxLine(max),
        loadKg: prRenfoSign(max).loadKg,
        sharePercent: prRenfoSharePercent(seed),
      },
      interferences: offered.flatMap((other) => {
        const interference = liftInterferenceBetween(seed, other.seed);
        return interference ? [{ movementId: other.movement.id, interference }] : [];
      }),
    };
  };
  return MOVEMENT_CATALOGUE_FAMILIES.map((family) => ({
    family,
    tiles: offered.filter((l) => l.seed.family === family).map(tile),
  })).filter((f) => f.tiles.length > 0);
}

export function prRenfoNote(data: PrRenfoData, movement: Movement, max: LiftStartMax): LiftNote {
  const lifts = data.movements.filter((m) => m.isLift);
  const { reps, beat } = prSessionNote(movement, lifts, data.records, data.catalogue, data.today);
  return beat.kind === "pr" ? { sign: "pr", loadKg: beat.loadKg, reps } : { ...prRenfoSign(max), reps: 1 };
}

export function prRenfoMaxLine({ kind, own, from }: LiftStartMax): LiftMaxLine {
  if (kind === "base") return { from: "start" };
  if (from !== null) return { from: "lift", lift: from };
  if (own?.source === "recorded") return { from: "record", performedOn: own.record.performedOn };
  return { from: "reps", reps: own?.source === "fromThreeRepMax" ? 3 : 5 };
}

/** Whether these lifts of the picker make a Renfo: 1 or 2 different ones. `planForLifts` keeps their order. */
export function prRenfoAccepts({ catalogue, movements }: PrRenfoData, ids: readonly string[]): boolean {
  const chosen = prRenfoLifts(movements, catalogue).filter((l) => ids.includes(l.movement.id));
  const names = chosen.map((l) => l.seed.name);
  return chosen.length === ids.length && renfoPlannerChooseLifts(names, catalogue) !== null;
}
