import { type Movement, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { MOVEMENT_CATALOGUE_FAMILIES } from "./movement-catalogue-rules";
import { prRulesCurrentPr } from "./pr-rules";
import type { LiftPrsToAttempt, PrSourceSet, PrToAttempt } from "./prs-to-attempt";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// Prs/Index.cshtml.cs, and the order that Prs/Progress.cshtml.cs shares with it: the PR board.

export interface PrBoardRow {
  readonly liftId: string;
  readonly name: string;
  /** The current PR at each rep count of REP_MAX_RECORD_REP_CHOICES, null without a record. */
  readonly prs: readonly (RepMaxRecord | null)[];
  readonly attempts: readonly PrToAttempt[];
  /** The set the line under the cells names: the newest one, the lowest rep count among equals. */
  readonly source: PrSourceSet | null;
}

/** A card: the key of a family, or null for "Autres lifts". */
export interface PrBoardGroup {
  readonly family: string | null;
  readonly rows: readonly PrBoardRow[];
}

/** The family of a lift; none for one that an athlete added, until the seed completes it. */
const familyOf = (movement: Movement, catalogue: MovementCatalogue) =>
  movementIsSeeded(movement) ? (movementCatalogueFind(catalogue, movement.nameKey)?.family ?? null) : null;

/** By family in the order of the catalogue, then the lifts without one; each by name. */
export function liftsInBoardOrder(lifts: readonly Movement[], catalogue: MovementCatalogue): readonly Movement[] {
  const rank = (movement: Movement) => {
    const at = MOVEMENT_CATALOGUE_FAMILIES.indexOf(familyOf(movement, catalogue) ?? "");
    return at < 0 ? MOVEMENT_CATALOGUE_FAMILIES.length : at;
  };
  return lifts.toSorted((a, b) => rank(a) - rank(b) || compareText(a.nameKey, b.nameKey));
}

/** The lifts with a record, one card per family. `attempts` is `prAttemptsReaderLoad` of the same data. */
export function prBoardOf(
  records: readonly RepMaxRecord[],
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
  attempts: readonly LiftPrsToAttempt[],
): readonly PrBoardGroup[] {
  const recorded = new Set(records.map((r) => r.movementId));
  const lifts = liftsInBoardOrder(
    movements.filter((m) => recorded.has(m.id)),
    catalogue,
  );
  const rows = lifts.map((lift) => {
    const ofLift = records.filter((r) => r.movementId === lift.id);
    const tried = attempts.find((a) => a.liftId === lift.id)?.attempts ?? [];
    const [newest] = tried.toSorted((a, b) => compareText(b.source.on, a.source.on) || a.reps - b.reps);
    return {
      family: familyOf(lift, catalogue),
      row: {
        liftId: lift.id,
        name: lift.name,
        prs: REP_MAX_RECORD_REP_CHOICES.map((reps) => prRulesCurrentPr(ofLift.filter((r) => r.reps === reps))),
        attempts: tried,
        source: newest?.source ?? null,
      },
    };
  });
  return [...MOVEMENT_CATALOGUE_FAMILIES, null]
    .map((family) => ({ family, rows: rows.filter((r) => r.family === family).map((r) => r.row) }))
    .filter((group) => group.rows.length > 0);
}
