import { catalogues } from "../../catalogues";
import { NEW_SESSION, readDraft } from "../../data/sessionDrafts";
import { allMovements, allRecords, shared, theAthlete } from "../../data/shared";
import type { Athlete } from "../../rules/athlete";
import type { Day } from "../../rules/days";
import { type Movements, movementKeyOf } from "../../rules/movement";
import { movementCatalogueFind } from "../../rules/movement-catalogue";
import { type MovementChoices, movementChoicesFind, newMovementChoices } from "../../rules/movement-choices";
import { partTextBenchmarkName, partTextBenchmarkOf } from "../../rules/part-text";
import { RENFO_PLANNER_HOLD_SECONDS, RENFO_PLANNER_MAX_HOLD_SECONDS } from "../../rules/renfo-planner";
import { sessionMaxesOfAll } from "../../rules/session-maxes";
import type { StepsSource } from "../../rules/session-steps";
import { setEffortViewRounded } from "../../rules/set-effort-view";
import { stepsGroupsOf, stepsSearchKeysOf } from "../../rules/steps-moves";
import type { StepsText } from "../../rules/steps-text";
import type { Database } from "../../storage/database";
import sessionErrorsFr from "../../texts/sessionErrors.fr.json";
import stepsFr from "../../texts/steps.fr.json";
import { reader } from "../../texts/texts";
import { partWords } from "../sessions/words";

export const texts = reader({ ...stepsFr, ...sessionErrorsFr });

/** What the rules of the steps write their words with. */
export const words: StepsText = {
  text: texts,
  side: (movement) => movementCatalogueFind(catalogues.movements, movementKeyOf(movement))?.perSide ?? null,
  warmupEnabled: true,
  hold: [RENFO_PLANNER_HOLD_SECONDS, RENFO_PLANNER_MAX_HOLD_SECONDS],
};

const theChoices = shared(async (data) => {
  const choices = newMovementChoices((await allMovements(data)).values(), catalogues.movements);
  return { choices, groups: stepsGroupsOf(choices), keys: stepsSearchKeysOf(choices, catalogues.aliases) };
});

/** What the pages of the entry read. */
export interface EntrySource {
  readonly data: Database;
  readonly athlete: Athlete;
  readonly choices: MovementChoices;
  /** The movements by id, as the rules take them. */
  readonly movements: Movements;
  readonly groups: ReturnType<typeof stepsGroupsOf>;
  /** What a search compares, by the id of the movement. */
  readonly keys: ReadonlyMap<string, string>;
  /** The draft that is there when the entry opens. */
  readonly draft: string | null;
}

export const readEntry = (data: Database): Promise<EntrySource> => readSource(data, NEW_SESSION);

/** `draft` is the id of the draft that goes on: a new session, or the one that is corrected. */
export async function readSource(data: Database, draft: string): Promise<EntrySource> {
  return {
    data,
    athlete: await theAthlete(data),
    movements: await allMovements(data),
    ...(await theChoices(data)),
    draft: await readDraft(data, draft),
  };
}

/** What the parts of a saved session are read with as steps; the 1RMs are those of `day`. */
export async function readSavedParts(
  data: Database,
  day: Day,
): Promise<{ readonly choices: MovementChoices; readonly source: StepsSource }> {
  const { choices } = await theChoices(data);
  const maxes = sessionMaxesOfAll(
    {
      records: await allRecords(data),
      lifts: [...(await allMovements(data)).values()].filter(({ isLift }) => isLift),
      catalogue: catalogues.movements,
    },
    day,
  );
  const source: StepsSource = {
    movement: (movement) => movementChoicesFind(choices, movement),
    figure: () => "",
    max: (lift) => {
      const found = maxes[lift.id];
      return found
        ? {
            max: setEffortViewRounded(found.max.loadKg).toString(),
            estimated: found.max.source !== "recorded" || found.max.converted,
          }
        : { max: "", estimated: false };
    },
    attempt: (part) => {
      const of = partTextBenchmarkOf(partWords, part);
      return of ? partTextBenchmarkName(partWords, of.benchmark, of.version) : null;
    },
  };
  return { choices, source };
}
