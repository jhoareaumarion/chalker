import { useEffect, useState } from "react";
import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { Icon } from "../../components/Icon";
import { PrTrySaved } from "../../components/PrTrySaved";
import { TextLink } from "../../components/TextLink";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { useData } from "../../data/useData";
import { addDays, type Day } from "../../rules/days";
import type { Decimal } from "../../rules/decimal";
import { frenchNumber } from "../../rules/french";
import { prAttemptsReaderLoad, prAttemptsReaderRaisedBy } from "../../rules/pr-attempts-reader";
import { prsRecordedOf, prTryLineSource } from "../../rules/prs-recorded";
import { PRS_TO_ATTEMPT_WEEKS_READ, type PrSourcePart } from "../../rules/prs-to-attempt";
import type { RepMaxRecord } from "../../rules/rep-max-record";
import type { Session } from "../../rules/session";
import { weightBesideLoad } from "../../rules/weight-beside";
import type { Database } from "../../storage/database";
import { bodyWeights, dismissals, sessions } from "../../storage/tables";
import afterSaveFr from "../../texts/afterSave.fr.json";
import { reader } from "../../texts/texts";

const texts = reader(afterSaveFr);

interface Saved {
  readonly sessionId: string;
  readonly records: readonly string[];
  /** A WOD records nothing, but its sets may say that a PR can be beaten. */
  readonly toTry: boolean;
}

let saved: Saved | null = null;

/** A session was just saved with these records: its page tells it, once (PrRecorder.cs). */
export function tellSaved(session: Session, added: readonly RepMaxRecord[]) {
  const wod = session.parts.some(({ type }) => type === "amrap" || type === "for_time" || type === "emom");
  saved = { sessionId: session.id, records: added.map(({ id }) => id), toTry: !session.isPlanned && wod };
}

/** The PRs that saving this session recorded, and those that it says can be beaten: on the page the save leads to. `hidden` keeps
    it while another tab of the page shows. */
export function AfterSave({ sessionId, hidden }: { sessionId: string; hidden?: boolean }) {
  const [told] = useState(() => (saved?.sessionId === sessionId ? saved : null));
  useEffect(() => {
    saved = null;
  }, []);
  return (
    told && (
      <div className="stack" hidden={hidden}>
        <Told {...told} />
      </div>
    )
  );
}

async function readSaved(data: Database, sessionId: string, ids: readonly string[], toTry: boolean, today: Day) {
  const [movements, records, athlete] = [await allMovements(data), await allRecords(data), await theAthlete(data)];
  const nameOf = (id: string) => movements.get(id)?.name ?? "";
  const weights = ids.length > 0 ? weightBesideLoad(await data.all(bodyWeights), athlete.showsWeightWithPrs) : null;
  const oldest = addDays(today, -PRS_TO_ATTEMPT_WEEKS_READ * 7);
  const lifts = toTry
    ? prAttemptsReaderLoad(
        {
          sessions: await data.all(sessions, "is_planned = 0 and performed_on >= ?", oldest),
          records,
          movements: [...movements.values()],
          dismissals: await data.all(dismissals),
        },
        catalogues.movements,
        today,
      )
    : [];
  return {
    recorded: prsRecordedOf(ids, records, nameOf, weights),
    toTry: prAttemptsReaderRaisedBy(lifts, sessionId).map(({ liftId, attempts }) => ({
      liftId,
      lift: nameOf(liftId),
      attempts,
      source: prTryLineSource(attempts),
    })),
  };
}

const kg = (load: Decimal) => texts("Load", frenchNumber(load, "0.##")).replace(" kg", "\u00a0kg");

const parts: Readonly<Record<PrSourcePart, keyof typeof afterSaveFr>> = {
  amrap: "Try.Part.Amrap",
  forTime: "Try.Part.ForTime",
  emom: "Try.Part.Emom",
  renfo: "Try.Part.Renfo",
  force: "Try.Part.Force",
};

function Told({ sessionId, records, toTry }: Saved) {
  const read = useData(readSaved, sessionId, records, toTry, useToday());
  if (!read) return null;
  const { recorded } = read;
  return (
    <>
      {recorded.length > 0 && (
        <Alert
          kind="pr"
          role="status"
          title={
            recorded.length === 1 ? texts("Prs.Recorded.One") : texts("Prs.Recorded.Many", String(recorded.length))
          }
        >
          <ul>
            {recorded.map(({ record, lift, gainKg, ratio }) => (
              <li key={record.id}>
                <strong>{texts("Prs.Recorded.Lift", lift, String(record.reps))}</strong>{" "}
                <span className="num">{kg(record.loadKg)}</span>
                {ratio && <span className="num">{texts("Prs.Recorded.Ratio", frenchNumber(ratio, "0.00"))}</span>}
                {gainKg && (
                  <>
                    {" "}
                    <span className="delta-up num">
                      <Icon name="i-up" small />
                      {texts("Prs.Recorded.Gain", frenchNumber(gainKg, "0.##"))}
                    </span>
                  </>
                )}
              </li>
            ))}
          </ul>
          <p>{texts("Prs.Recorded.Hint")}</p>
          <p>
            <TextLink href="#/prs">{texts("Prs.Recorded.Board")}</TextLink>
          </p>
        </Alert>
      )}
      {read.toTry.map(
        ({ liftId, lift, attempts, source }) =>
          source && (
            <PrTrySaved
              key={liftId}
              href="#/"
              title={texts("Try.Saved.Title", lift)}
              tries={attempts.map(({ reps, prKg, estimateKg }) => ({
                reps: `${reps}RM`,
                record: kg(prKg),
                estimate: kg(estimateKg),
              }))}
              source={texts(
                "Try.Saved.Text",
                String(source.reps),
                frenchNumber(source.loadKg, "0.##"),
                texts(parts[source.part]),
              )}
            />
          ),
      )}
    </>
  );
}
