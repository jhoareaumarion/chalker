import { useState } from "react";
import { catalogues } from "../../catalogues";
import { localNow } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { sessionAgainDate, sessionAgainIsScored, sessionAgainPartsOf } from "../../rules/filled-entry";
import { frenchDay } from "../../rules/french";
import { newStepsSummaryEntry, type StepsEntry } from "../../rules/steps-flow";
import type { Database } from "../../storage/database";
import { newId } from "../../storage/ids";
import { sessions } from "../../storage/tables";
import { Entry } from "../entry/Entry";
import { readSavedParts, texts } from "../entry/source";
import { NoScreen } from "../NoScreen";

/** What the entry of « Refaire un autre jour » begins with; null for a session that is gone or cannot be entered today. */
async function readAgain(data: Database, id: string): Promise<StepsEntry | null> {
  const session = await data.find(sessions, id);
  if (!session) return null;
  const { day, time } = localNow();
  const now = `${day}T${time.slice(0, 5)}:00`;
  const parts = sessionAgainPartsOf(
    session,
    await allMovements(data),
    { ...(await readSavedParts(data, day)), benchmarks: catalogues.benchmarks },
    new Date().toISOString(),
    now,
    newId,
  );
  if (!parts) return null;
  const said = sessionAgainIsScored(session) ? "Filled.Again.Said.Score" : "Filled.Again.Said";
  return newStepsSummaryEntry(parts, texts("Filled.Again"), {
    origin: id,
    said: texts(said, frenchDay(session.performedOn, "ddd d MMM")),
    date: sessionAgainDate(session, now),
  });
}

/** « Refaire un autre jour »: a new session with the parts of this one. */
function Again({ id }: { id: string }) {
  const read = useData(readAgain, id);
  if (read === undefined) return null;
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={texts("Filled.Again")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  return <Opened asked={read} />;
}

/** As it was when it was opened: the clock and the data move on while it is entered. */
function Opened({ asked }: { asked: StepsEntry }) {
  const [first] = useState(asked);
  return <Entry asked={first} />;
}

export default page("/sessions/:id/again", Again);
