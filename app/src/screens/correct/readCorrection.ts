import { catalogues } from "../../catalogues";
import { readDraft } from "../../data/sessionDrafts";
import { allMovements, allRecords } from "../../data/shared";
import { movementChoicesFind } from "../../rules/movement-choices";
import { partTextBenchmarkName, partTextBenchmarkOf } from "../../rules/part-text";
import { sessionMaxesOfAll } from "../../rules/session-maxes";
import { setEffortViewRounded } from "../../rules/set-effort-view";
import { stepsCorrectionOf } from "../../rules/steps-correct";
import type { Database } from "../../storage/database";
import { readSource } from "../entry/source";
import { rowsOf } from "../sessions/readSessions";
import { partWords } from "../sessions/words";

/** All that the correction of a session reads; `gone` when there is none with this id. */
export async function readCorrection(data: Database, id: string) {
  const [row] = await rowsOf(data, "id = ?", id);
  if (!row) return { gone: data, drafted: (await readDraft(data, id)) !== null } as const;
  const { session } = row;
  const source = await readSource(data, id);
  const all = await allMovements(data);
  const maxes = sessionMaxesOfAll(
    {
      records: await allRecords(data),
      lifts: [...all.values()].filter(({ isLift }) => isLift),
      catalogue: catalogues.movements,
    },
    session.performedOn,
  );
  const parts = stepsCorrectionOf(session, all, {
    movement: (movement) => movementChoicesFind(source.choices, movement),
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
  });
  return { gone: null, row, source, movements: all, parts };
}

export type CorrectionRead = Extract<Awaited<ReturnType<typeof readCorrection>>, { readonly gone: null }>;
