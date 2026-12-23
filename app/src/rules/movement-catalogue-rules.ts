import type { Decimal } from "./decimal";
import { LIFT_INTERFERENCE_EXPLICIT_REASONS } from "./lift-interference";
import { type Movement, movementIsSeeded, movementKeyOf } from "./movement";
import {
  type ExplicitInterference,
  type MovementCatalogue,
  movementCatalogueFind,
  newMovementCatalogue,
  type SeedMovement,
} from "./movement-catalogue";
import { MOVEMENT_NAME_MAX_LENGTH, MOVEMENT_NAME_MIN_LENGTH, movementIsValidName } from "./movement-rules";
import { type QuantityUnit, quantityFromCode } from "./quantity";
import {
  decimal,
  flag,
  InvalidCatalogueError,
  list,
  oneOf,
  optional,
  type Reader,
  readSeedFile,
  record,
  text,
  whole,
  withDefault,
} from "./seed-file";
import type { Skill, SkillSupport, SupportEvidence, SupportLevel } from "./skill-catalogue";
import { trim } from "./strings";

// MovementCatalogue.cs, the rest: the check of the seed and the searches.

/** Lift families, in the order the PR board shows them. */
export const MOVEMENT_CATALOGUE_FAMILIES: readonly string[] = ["squat", "deadlift", "press", "clean", "snatch"];

/** What a movement can be done with, in the order the equipment list shows them. */
export const MOVEMENT_CATALOGUE_IMPLEMENT_NAMES: readonly string[] = [
  "barbell",
  "dumbbell",
  "kettlebell",
  "box",
  "rings",
  "pull-up-bar",
  "light-band",
  "medium-band",
  "heavy-band",
  "wall",
  "wall-ball-target",
  "rower",
  "ski-erg",
  "bike-erg",
  "echo-bike",
  "jump-rope",
  "pvc-pipe",
];

/** The movement patterns of the lifts. */
export const MOVEMENT_CATALOGUE_PATTERNS: readonly string[] = [
  "squat",
  "hinge",
  "clean",
  "snatch",
  "overhead-press",
  "jerk",
  "horizontal-press",
];

/** Groups of the other movements, in the order the movement picker shows them. */
export const MOVEMENT_CATALOGUE_GROUPS: readonly string[] = ["cardio", "gymnastics", "weights", "rest"];

/** The muscle groups of the muscle map. */
export const MOVEMENT_CATALOGUE_MUSCLES: readonly string[] = [
  "quads",
  "glutes",
  "hamstrings",
  "calves",
  "erectors",
  "abs",
  "lats",
  "traps",
  "pecs",
  "delts",
  "biceps",
  "triceps",
  "forearms",
];

/** The rungs of the ladder of scaling that has this movement, the easiest first; null for a movement in none. */
export function movementCatalogueLadderOf(
  catalogue: MovementCatalogue,
  nameKey: string,
): readonly SeedMovement[] | null {
  const ladder = movementCatalogueFind(catalogue, nameKey)?.ladder ?? null;
  if (ladder === null) return null;
  return catalogue.all.filter((m) => m.ladder === ladder).sort((a, b) => (a.rung ?? 0) - (b.rung ?? 0));
}

const spacedKey = (name: string) => movementKeyOf(name.replaceAll("-", " "));

/** The movement of a skill, named like it, a hyphen reading as a space (Single-under, Single under). */
export const movementCatalogueOfSkill = (catalogue: MovementCatalogue, skill: Skill): SeedMovement | null =>
  movementCatalogueFind(catalogue, movementKeyOf(skill.name)) ??
  catalogue.all.find((m) => spacedKey(m.name) === spacedKey(skill.name)) ??
  null;

/**
 * The ratios `oneRepMaxesOf` takes for `lift`, by movement id: its own and those of the seeded lifts of its family.
 * Empty for a lift without a ratio.
 */
export function movementCatalogueRatiosFor(
  catalogue: MovementCatalogue,
  lift: Movement,
  lifts: readonly Movement[],
): Readonly<Record<string, Decimal>> {
  const seeded = (movement: Movement) =>
    movementIsSeeded(movement) ? movementCatalogueFind(catalogue, movement.nameKey) : null;
  const own = seeded(lift);
  const ratios: Record<string, Decimal> = {};
  if (!own || own.maxRatio === null) return ratios;
  // The first movement of an id counts, whether or not it has a ratio.
  const byId = new Map([...lifts, lift].reverse().map((m) => [m.id, m]));
  for (const { id } of [...lifts, lift]) {
    const movement = byId.get(id);
    const seed = movement && seeded(movement);
    if (seed && seed.family === own.family && seed.maxRatio !== null) ratios[id] = seed.maxRatio;
  }
  return ratios;
}

interface SeedEntry {
  name: string | null;
  lift: boolean | null;
  family: string | null;
  group: string | null;
  muscles: { principal: string[] | null; secondary: string[] | null; support: string[] | null } | null;
  unit: string | null;
  implements: string[] | null;
  rest: boolean | null;
  maxRatio: Decimal | null;
  drop: boolean | null;
  variantOf: string | null;
  isolation: boolean | null;
  power: boolean | null;
  supportedBy: SkillSupportEntry[] | null;
  techniqueLimited: boolean | null;
  pattern: string | null;
  contains: string[] | null;
  interferesWith: ExplicitInterference[] | null;
  ladder: string | null;
  rung: number | null;
  perSide: string | null;
}

/** A support as written: a movement may be missing, which the checks say. */
export type SkillSupportEntry = Omit<SkillSupport, "movement"> & { movement: string | null };

export const supportReader: Reader<SkillSupportEntry> = record<SkillSupportEntry>({
  movement: optional(text),
  level: withDefault(oneOf<SupportLevel>(["principal", "secondary", "support"]), "principal"),
  evidence: withDefault(
    oneOf<SupportEvidence>(["training", "weakTraining", "emg", "coaching", "inference"]),
    "training",
  ),
  fallback: withDefault(flag, false),
});

const texts = optional(list(text));

const fileReader = record<{ movements: SeedEntry[] | null }>({
  movements: optional(
    list(
      record<SeedEntry>({
        name: optional(text),
        lift: optional(flag),
        family: optional(text),
        group: optional(text),
        muscles: optional(record({ principal: texts, secondary: texts, support: texts })),
        unit: optional(text),
        implements: texts,
        rest: optional(flag),
        maxRatio: optional(decimal),
        drop: optional(flag),
        variantOf: optional(text),
        isolation: optional(flag),
        power: optional(flag),
        supportedBy: optional(list(supportReader)),
        techniqueLimited: optional(flag),
        pattern: optional(text),
        contains: texts,
        interferesWith: optional(
          list(
            record<ExplicitInterference>({
              lift: optional(text),
              level: optional(text),
              reason: optional(text),
            }),
          ),
        ),
        ladder: optional(text),
        rung: optional(whole),
        perSide: optional(text),
      }),
    ),
  ),
});

// `$` of C# also takes a line break at the end.
const KEBAB = /^[a-z0-9]+(-[a-z0-9]+)*\n?$/;

const TIMED_OR_CALORIES: readonly (QuantityUnit | null)[] = ["second", "minute", "cal", "calPerHour"];

/** Reads and validates the seed file. Throws `InvalidCatalogueError` listing every problem. */
export function movementCatalogueParse(json: string): MovementCatalogue {
  const file = readSeedFile("movement", json, fileReader);
  const errors: string[] = [];
  const movements: SeedMovement[] = [];
  const keys = new Set<string>();
  for (const entry of file?.movements ?? []) {
    const name = entry.name ?? "";
    const label = `'${name}'`;
    if (!movementIsValidName(name)) {
      errors.push(`${label}: a name has ${MOVEMENT_NAME_MIN_LENGTH} to ${MOVEMENT_NAME_MAX_LENGTH} characters.`);
    } else if (name !== trim(name)) {
      errors.push(`${label}: the name has leading or trailing spaces.`);
    } else if (keys.has(movementKeyOf(name))) {
      errors.push(`${label}: the name is listed twice (names are compared trimmed and case-insensitive).`);
    } else {
      keys.add(movementKeyOf(name));
    }

    if (entry.lift === null) {
      errors.push(`${label}: 'lift' is required.`);
    } else if (entry.lift) {
      if (entry.family === null || !MOVEMENT_CATALOGUE_FAMILIES.includes(entry.family)) {
        errors.push(`${label}: a lift needs a family among ${MOVEMENT_CATALOGUE_FAMILIES.join(", ")}.`);
      }
      if (entry.group !== null) errors.push(`${label}: a lift has a family, not a group.`);
    } else {
      if (entry.group === null || !MOVEMENT_CATALOGUE_GROUPS.includes(entry.group)) {
        errors.push(
          `${label}: a movement that is not a lift needs a group among ${MOVEMENT_CATALOGUE_GROUPS.join(", ")}.`,
        );
      }
      if (entry.family !== null) errors.push(`${label}: only a lift has a family.`);
    }

    let unit: QuantityUnit | null = null;
    if (entry.unit !== null) {
      unit = quantityFromCode(entry.unit);
      if (unit === null) errors.push(`${label}: unknown unit '${entry.unit}'.`);
    }

    const implementNames = entry.implements ?? [];
    errors.push(
      ...implementNames
        .filter((i) => !MOVEMENT_CATALOGUE_IMPLEMENT_NAMES.includes(i))
        .map((i) => `${label}: unknown implement '${i}'.`),
    );
    if (implementNames.includes("dumbbell") && implementNames.includes("kettlebell")) {
      errors.push(`${label}: a movement is a dumbbell or a kettlebell one, not both.`);
    }

    const ratio = entry.maxRatio;
    if (ratio !== null && (entry.lift !== true || !ratio.greaterThan(0) || ratio.greaterThan(1))) {
      errors.push(`${label}: only a lift has a 'maxRatio', above 0 and at most 1.`);
    }

    // What is dropped is a loaded barbell.
    if (entry.drop === true && entry.lift !== true && !implementNames.includes("barbell")) {
      errors.push(`${label}: only a barbell movement has 'drop'.`);
    }
    if (entry.variantOf !== null && !KEBAB.test(entry.variantOf)) {
      errors.push(`${label}: 'variantOf' is a key in kebab case, such as 'overhead-press'.`);
    }
    if (entry.ladder !== null && !KEBAB.test(entry.ladder)) {
      errors.push(`${label}: 'ladder' is a key in kebab case, such as 'push-up'.`);
    }
    if ((entry.ladder === null) !== (entry.rung === null)) errors.push(`${label}: 'ladder' and 'rung' go together.`);
    if (entry.rung !== null && entry.rung < 1) errors.push(`${label}: 'rung' counts from 1.`);

    // A variant keeps the reps of the set, so every rung counts reps.
    if (entry.ladder !== null && (entry.lift === true || entry.rest === true || TIMED_OR_CALORIES.includes(unit))) {
      errors.push(
        `${label}: a rung of a ladder is neither a lift, a rest nor a movement timed or counted in calories.`,
      );
    }

    if (entry.perSide !== null && entry.perSide !== "arm" && entry.perSide !== "leg") {
      errors.push(`${label}: 'perSide' is 'arm' or 'leg'.`);
    }

    // The mark says what the reps are for, so a movement without reps has none.
    if (
      entry.perSide !== null &&
      (entry.lift === true || entry.rest === true || unit === "m" || TIMED_OR_CALORIES.includes(unit))
    ) {
      errors.push(`${label}: only a movement counted in reps, neither a lift nor a rest, has 'perSide'.`);
    }

    if (entry.isolation === true && entry.power === true) {
      errors.push(`${label}: a movement is an isolation or a power one, not both.`);
    }
    if (entry.lift !== true && (entry.supportedBy !== null || entry.techniqueLimited !== null)) {
      errors.push(`${label}: only a lift has 'supportedBy' or 'techniqueLimited'.`);
    }
    if (entry.techniqueLimited === true && (entry.supportedBy ?? []).length === 0) {
      errors.push(
        `${label}: 'techniqueLimited' needs a 'supportedBy', as only a lift offered for a Renfo can be limited by technique.`,
      );
    }
    if (entry.lift !== true && (entry.pattern !== null || entry.contains !== null || entry.interferesWith !== null)) {
      errors.push(`${label}: only a lift has a 'pattern', 'contains' or 'interferesWith'.`);
    }
    if (entry.pattern !== null && !MOVEMENT_CATALOGUE_PATTERNS.includes(entry.pattern)) {
      errors.push(`${label}: unknown pattern '${entry.pattern}'.`);
    }
    errors.push(
      ...(entry.contains ?? [])
        .filter((c) => !MOVEMENT_CATALOGUE_PATTERNS.includes(c))
        .map((c) => `${label}: unknown pattern '${c}' in 'contains'.`),
    );
    if ((entry.contains?.length ?? 0) > 0 && entry.pattern === null) {
      errors.push(`${label}: 'contains' needs a 'pattern'.`);
    }

    const movement: SeedMovement = {
      name,
      isLift: entry.lift ?? false,
      family: entry.family,
      group: entry.group,
      muscles: { principal: [], secondary: [], support: [] },
      unit,
      implements: implementNames,
      isRest: false,
      maxRatio: entry.maxRatio,
      drop: entry.drop ?? false,
      variantOf: entry.variantOf,
      isolation: entry.isolation ?? false,
      power: entry.power ?? false,
      techniqueLimited: entry.techniqueLimited ?? false,
      pattern: entry.pattern,
      ladder: entry.ladder,
      rung: entry.rung,
      perSide: entry.perSide,
      contains: entry.contains ?? [],
      interferesWith: entry.interferesWith ?? [],
      // A support without a movement is refused below: nothing is built from it.
      supportedBy: (entry.supportedBy ?? []) as readonly SkillSupport[],
    };

    if (entry.rest === true) {
      // The rest is a line of the WOD, not a movement: no muscles, no unit, no implement.
      if (
        entry.group !== "rest" ||
        entry.muscles !== null ||
        entry.unit !== null ||
        implementNames.length > 0 ||
        entry.lift === true ||
        entry.variantOf !== null ||
        entry.isolation === true ||
        entry.power === true
      ) {
        errors.push(
          `${label}: a rest is in the 'rest' group and has no muscles, unit, implement, family of variants or mark.`,
        );
      }
      movements.push({
        ...movement,
        isLift: false,
        family: null,
        group: "rest",
        unit: null,
        implements: null,
        isRest: true,
        maxRatio: null,
        drop: false,
        variantOf: null,
        isolation: false,
        power: false,
        techniqueLimited: false,
        pattern: null,
        ladder: null,
        rung: null,
        perSide: null,
        contains: [],
        interferesWith: [],
        supportedBy: [],
      });
      continue;
    }

    if (entry.group === "rest") errors.push(`${label}: only a rest is in the 'rest' group.`);

    if (entry.muscles === null) {
      errors.push(`${label}: 'muscles' is required.`);
      continue;
    }
    const principal = entry.muscles.principal ?? [];
    const secondary = entry.muscles.secondary ?? [];
    const support = entry.muscles.support ?? [];
    const listed = [...principal, ...secondary, ...support];
    errors.push(
      ...[...new Set(listed.filter((m) => !MOVEMENT_CATALOGUE_MUSCLES.includes(m)))].map(
        (m) => `${label}: unknown muscle '${m}'.`,
      ),
    );
    errors.push(
      ...[...new Set(listed)]
        .filter((m) => listed.indexOf(m) !== listed.lastIndexOf(m))
        .map((m) => `${label}: the muscle '${m}' is listed more than once.`),
    );
    movements.push({ ...movement, muscles: { principal, secondary, support } });
  }

  errors.push(...ladderProblems(movements), ...supportProblems(movements), ...interferenceProblems(movements));
  for (const [variantOf, members] of groupBy(movements, (m) => m.variantOf)) {
    if (members.length === 1) {
      errors.push(`'${members[0]?.name}': it is the only movement of the family of variants '${variantOf}'.`);
    }
  }
  if (movements.length === 0 && errors.length === 0) errors.push("The file lists no movement.");

  if (errors.length > 0) throw new InvalidCatalogueError("movement", errors);
  return newMovementCatalogue(movements);
}

/** `GroupBy` of the movements that have the key, in the order each key first appears. */
function groupBy(movements: readonly SeedMovement[], key: (m: SeedMovement) => string | null) {
  const groups = new Map<string, SeedMovement[]>();
  for (const movement of movements) {
    const value = key(movement);
    if (value === null) continue;
    groups.set(value, [...(groups.get(value) ?? []), movement]);
  }
  return groups;
}

/** A ladder has at least two rungs, numbered 1 to n with none twice. */
function ladderProblems(movements: readonly SeedMovement[]): string[] {
  const rungsOnly = movements.filter((m) => m.rung !== null);
  return [...groupBy(rungsOnly, (m) => m.ladder)].flatMap(([ladder, members]) => {
    const rungs = members.map((m) => m.rung ?? 0).sort((a, b) => a - b);
    if (members.length < 2) return [`'${members[0]?.name}': it is the only rung of the ladder '${ladder}'.`];
    return rungs.every((rung, i) => rung === i + 1)
      ? []
      : [`The ladder '${ladder}' numbers its rungs ${rungs.join(", ")}: they go from 1 to ${rungs.length}, each once.`];
  });
}

const firstByKey = (movements: readonly SeedMovement[]) =>
  new Map([...movements].reverse().map((m) => [movementKeyOf(m.name), m]));

/** A support is a movement of the file, not the lift itself, not a rest, listed once, and has no fallback mark. */
function supportProblems(movements: readonly SeedMovement[]): string[] {
  const byKey = firstByKey(movements);
  const problems: string[] = [];
  for (const lift of movements) {
    const seen = new Set<string>();
    for (const support of lift.supportedBy as readonly SkillSupportEntry[]) {
      const key = movementKeyOf(support.movement ?? "");
      const name = support.movement ?? "";
      if (support.fallback) {
        problems.push(`'${lift.name}': '${name}' has a fallback mark, which only a skill's support has.`);
      }
      const found = byKey.get(key);
      if (seen.has(key)) problems.push(`'${lift.name}': '${name}' is listed twice.`);
      else if (key === movementKeyOf(lift.name)) problems.push(`'${lift.name}': it is listed as its own support.`);
      else if (!found || found.isRest) problems.push(`'${lift.name}': unknown movement '${name}'.`);
      seen.add(key);
    }
  }
  return problems;
}

/** An explicit pair names another lift of the file, not the lift itself, once, with a known level and reason. */
function interferenceProblems(movements: readonly SeedMovement[]): string[] {
  const byKey = firstByKey(movements);
  const problems: string[] = [];
  for (const movement of movements) {
    const seen = new Set<string>();
    for (const pair of movement.interferesWith) {
      const key = movementKeyOf(pair.lift ?? "");
      const lift = pair.lift ?? "";
      const found = byKey.get(key);
      if (seen.has(key)) problems.push(`'${movement.name}': '${lift}' is listed twice in 'interferesWith'.`);
      else if (key === movementKeyOf(movement.name)) {
        problems.push(`'${movement.name}': it is listed as interfering with itself.`);
      } else if (!found) problems.push(`'${movement.name}': unknown movement '${lift}' in 'interferesWith'.`);
      else if (!found.isLift) problems.push(`'${movement.name}': '${lift}' in 'interferesWith' is not a lift.`);
      seen.add(key);

      if (pair.level !== "strong" && pair.level !== "moderate") {
        problems.push(`'${movement.name}': the level of '${lift}' in 'interferesWith' is 'strong' or 'moderate'.`);
      }
      if (pair.reason === null || !LIFT_INTERFERENCE_EXPLICIT_REASONS.includes(pair.reason)) {
        problems.push(
          `'${movement.name}': the reason of '${lift}' in 'interferesWith' is one of ${LIFT_INTERFERENCE_EXPLICIT_REASONS.join(", ")}.`,
        );
      }
    }
  }
  return problems;
}
