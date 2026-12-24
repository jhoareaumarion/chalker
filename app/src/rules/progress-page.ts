import type { BodyWeight } from "./body-weight";
import type { Movement } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { liftsInBoardOrder } from "./pr-board";
import type { RepMaxRecord } from "./rep-max-record";
import { type ProgressCard, progressOf, weightBesideLoad } from "./weight-beside";
import type { DayWeight } from "./weight-of-day";

// Prs/Progress.cshtml.cs: « Progrès », the ratios of the records to the weight, lift by lift.

export interface ProgressPage {
  /** In the order of the PR board. */
  readonly cards: readonly (ProgressCard & { readonly name: string })[];
  readonly days: readonly DayWeight[];
  readonly curve: readonly DayWeight[];
}

/** For an athlete who shows their weight: the page and its tab are not there otherwise. */
export function progressPageOf(
  records: readonly RepMaxRecord[],
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
  weights: readonly BodyWeight[],
): ProgressPage {
  const ofDay = weightBesideLoad(weights, true);
  if (!ofDay) return { cards: [], days: [], curve: [] };
  const { cards, days, curve } = progressOf(records, ofDay);
  const ordered = liftsInBoardOrder(
    movements.filter((m) => cards.some((c) => c.movementId === m.id)),
    catalogue,
  ).flatMap((lift) => cards.filter((c) => c.movementId === lift.id).map((card) => ({ ...card, name: lift.name })));
  return { cards: ordered, days, curve };
}
