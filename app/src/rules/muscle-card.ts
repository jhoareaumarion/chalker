import type { MuscleLevels } from "./movement-catalogue";

// _MuscleCard.cshtml: the levels of muscles as the card of the site writes them, with the texts of `Prs`.

/** A text of the site by its key. */
export type MuscleCardText = (key: string) => string;

/** Which words name the levels: those of a lift or a session, of the volume, or of the fatigue. */
export type MuscleCardWords = "Muscles" | "Volume" | "Fatigue";

export interface MuscleCardLevel {
  /** 3 the most; 0 for those that did not work. */
  readonly intensity: 0 | 1 | 2 | 3;
  readonly name: string;
  /** « Quadriceps, fessiers ». */
  readonly muscles: string;
}

export interface MuscleCardValues {
  /** For the map. */
  readonly muscles: Readonly<Record<string, 1 | 2 | 3>>;
  readonly levels: readonly MuscleCardLevel[];
}

/** « Quadriceps, fessiers »: the names after the first one in lower case. */
export const muscleCardNames = (ids: readonly string[], text: MuscleCardText): string =>
  ids.map((id, i) => (i === 0 ? text(`Muscle.${id}`) : text(`Muscle.${id}`).toLocaleLowerCase("fr-FR"))).join(", ");

/** What the card shows: the levels that have muscles, then, when `untouched` is given, those that did not work. */
export function muscleCardOf(
  levels: MuscleLevels,
  words: MuscleCardWords,
  text: MuscleCardText,
  untouched: readonly string[] = [],
): MuscleCardValues {
  const by = [
    ["Principal", 3, levels.principal],
    ["Secondary", 2, levels.secondary],
    ["Support", 1, levels.support],
  ] as const;
  return {
    muscles: Object.fromEntries(by.flatMap(([, intensity, ids]) => ids.map((id) => [id, intensity]))),
    levels: [...by, ["None", 0, untouched] as const]
      .filter(([, , ids]) => ids.length > 0)
      .map(([level, intensity, ids]) => ({
        intensity,
        name: text(`${words}.${level}`),
        muscles: muscleCardNames(ids, text),
      })),
  };
}
