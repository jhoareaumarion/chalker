import type { BodyWeight } from "./body-weight";
import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { type LiftHistoryRow, liftHistoryOf } from "./lift-history";
import { movementIsSeeded } from "./movement";
import { type MovementCatalogue, type MuscleLevels, movementCatalogueFind } from "./movement-catalogue";
import { type PrAttemptsData, prAttemptsReaderLoad } from "./pr-attempts-reader";
import type { PrToAttempt } from "./prs-to-attempt";
import { REP_MAX_RECORD_REP_CHOICES } from "./rep-max-record";
import { liftWeightCurve, weightBesideLoad } from "./weight-beside";
import { type DayWeight, weightOfDayOf } from "./weight-of-day";

// Lifts/Lift.cshtml.cs: the page of a lift, at one rep count.

export interface LiftPageData extends PrAttemptsData {
  readonly weights: readonly BodyWeight[];
  /** The athlete did not hide the weight beside the records. */
  readonly showsWeight: boolean;
}

export interface LiftPage {
  readonly liftId: string;
  readonly name: string;
  /** Only for a lift of the seed. */
  readonly muscles: MuscleLevels | null;
  readonly reps: number;
  readonly history: readonly LiftHistoryRow[];
  /** The PR to attempt at this rep count. */
  readonly attempt: PrToAttempt | null;
  /** The weight under the records; empty when it does not show. */
  readonly curve: readonly DayWeight[];
  /** The records that have a weight: a dot on the curve each, with its load. */
  readonly points: readonly (DayWeight & { readonly loadKg: Decimal })[];
  /** The days of the records without a weigh-in: they have no ratio. */
  readonly withoutWeight: readonly Day[];
}

/** Null when `liftId` is no lift. A rep count that is none of the choices gives the first. */
export function liftPageOf(
  data: LiftPageData,
  catalogue: MovementCatalogue,
  today: Day,
  liftId: string,
  asked: number | null,
): LiftPage | null {
  const lift = data.movements.find((m) => m.id === liftId && m.isLift);
  if (!lift) return null;
  const reps = REP_MAX_RECORD_REP_CHOICES.find((n) => n === asked) ?? REP_MAX_RECORD_REP_CHOICES[0];
  const records = data.records.filter((r) => r.movementId === liftId && r.reps === reps);
  const weights = weightBesideLoad(data.weights, data.showsWeight);
  const history = liftHistoryOf(records, weights ?? weightOfDayOf([]));
  const attempts = history.length > 0 ? prAttemptsReaderLoad(data, catalogue, today, liftId) : [];
  return {
    liftId,
    name: lift.name,
    muscles: movementIsSeeded(lift) ? (movementCatalogueFind(catalogue, lift.nameKey)?.muscles ?? null) : null,
    reps,
    history,
    attempt: attempts.flatMap((a) => a.attempts).find((a) => a.reps === reps) ?? null,
    curve: weights ? liftWeightCurve(records, weights, today) : [],
    points: history.flatMap(({ record, weightKg }) =>
      weightKg ? [{ day: record.performedOn, kg: weightKg, loadKg: record.loadKg }] : [],
    ),
    withoutWeight: history.filter((row) => row.ratio === null).map((row) => row.record.performedOn),
  };
}
