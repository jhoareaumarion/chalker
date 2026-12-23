import { Decimal } from "./decimal";

// BarbellPlates.cs: the plates of a load, the same on each side of the bar. A list is that of one side, the largest first.

/** The plates there are, in kg. */
export const BARBELL_PLATES_SIZES: readonly Decimal[] = ["20", "15", "10", "5", "2.5", "1.25"].map(Decimal.of);

const SMALLEST = Decimal.of("1.25");

/** Two of the smallest plates, one on each side. */
const STEP = SMALLEST.times(2);

/** A size counted in smallest plates, as a side is. */
const unitsOf = (plate: Decimal) => plate.dividedBy(SMALLEST).toInteger();

const UNITS = BARBELL_PLATES_SIZES.map(unitsOf);

const sideUnits = (loadKg: Decimal, barKg: Decimal) => loadKg.minus(barKg).dividedBy(STEP).toInteger();

/** Whether plates on the bar give exactly this load; the bar alone counts. */
export const barbellPlatesMakes = (loadKg: Decimal, barKg: Decimal) =>
  !loadKg.lessThan(barKg) && loadKg.minus(barKg).remainder(STEP).equals(0);

/**
 * The fewest plates a side from which every one of these loads can be made, taking plates off and putting them back. A
 * load that cannot be made asks for none.
 */
export function barbellPlatesFewest(loadsKg: readonly Decimal[], barKg: Decimal): readonly Decimal[] {
  const targets = loadsKg
    .filter((load) => barbellPlatesMakes(load, barKg))
    .map((load) => sideUnits(load, barKg))
    .filter((units) => units > 0);
  if (targets.length === 0) return [];
  const most = Math.max(...targets);
  const wanted = targets.reduce((all, units) => all | (1n << BigInt(units)), 0n);

  // Bit n of `reach`: the chosen plates can add up to n.
  const search = (more: number, from: number, sum: number, reach: bigint): readonly number[] | null => {
    if (more === 0) return (reach & wanted) === wanted ? [] : null;
    for (const [i, units] of UNITS.entries()) {
      if (i < from) continue;
      // The next sizes are smaller: they cannot reach the heaviest load either.
      if (sum + more * units < most) return null;
      const others = search(more - 1, i, sum + units, reach | (reach << BigInt(units)));
      if (others) return [units, ...others];
    }
    return null;
  };

  // One plate more until every load is reached.
  for (let count = 1; ; count++) {
    const chosen = search(count, 0, 0, 1n);
    if (chosen) return chosen.map((units) => SMALLEST.times(units));
  }
}

/**
 * The plates a side for a load, the fewest of those taken out, or of all when they do not make it. Null when no plates
 * make the load.
 */
export function barbellPlatesSide(
  loadKg: Decimal,
  barKg: Decimal,
  takenOut: readonly Decimal[],
): readonly Decimal[] | null {
  if (!barbellPlatesMakes(loadKg, barKg)) return null;

  const units = sideUnits(loadKg, barKg);
  // The fewest plates for each number of units; missing when those seen so far do not make it.
  const best: (readonly Decimal[] | undefined)[] = [[]];
  for (const plate of takenOut.toSorted((a, b) => b.compare(a))) {
    const size = unitsOf(plate);
    for (let sum = units; sum >= size; sum--) {
      const less = best[sum - size];
      const now = best[sum];
      if (less && (!now || now.length > less.length + 1)) best[sum] = [...less, plate];
    }
  }
  const found = best[units];
  if (found) return found;

  let left = units;
  return BARBELL_PLATES_SIZES.flatMap((plate) => {
    const size = unitsOf(plate);
    const count = Math.trunc(left / size);
    left -= count * size;
    return Array.from({ length: count }, () => plate);
  });
}

/** The plates a side that these loads use among those taken out: of each size, the most one load takes. */
export function barbellPlatesUsed(
  loadsKg: readonly Decimal[],
  barKg: Decimal,
  takenOut: readonly Decimal[],
): readonly Decimal[] {
  const sides = loadsKg.map((load) => barbellPlatesSide(load, barKg, takenOut) ?? []);
  // Every plate is one of the sizes.
  return BARBELL_PLATES_SIZES.flatMap((size) => {
    const most = Math.max(0, ...sides.map((side) => side.filter((plate) => plate.equals(size)).length));
    return Array.from({ length: most }, () => size);
  });
}
