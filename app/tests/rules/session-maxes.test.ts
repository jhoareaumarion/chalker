import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { sessionMaxesOf, sessionMaxesOfAll, sessionMaxesPrSets } from "../../src/rules/session-maxes";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

interface Input {
  session: Session;
  records: RepMaxRecord[];
}

const lifts = [...movements.values()].filter((m) => m.isLift);

compare("session-maxes", ({ session, records }: Input) => {
  const maxes = { records, lifts, catalogue: movementCatalogue };
  return {
    of: sessionMaxesOf(maxes, session.parts, movements, session.performedOn),
    ofAll: sessionMaxesOfAll(maxes, session.performedOn),
    prSets: [...sessionMaxesPrSets(maxes, session)],
  };
});
