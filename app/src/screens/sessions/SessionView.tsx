import { type ReactNode, useState } from "react";
import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { LinkButton } from "../../components/LinkButton";
import { MuscleCard } from "../../components/MuscleCard";
import { PartTabs } from "../../components/PartTabs";
import { RunChip } from "../../components/RunChip";
import { Tag } from "../../components/Tag";
import { BACK } from "../../navigation";
import { muscleCardOf } from "../../rules/muscle-card";
import { partTextCopied } from "../../rules/part-text";
import {
  sessionRowDifferencesOf,
  sessionRowIsDue,
  sessionRowIsModified,
  sessionRowName,
  sessionRowScores,
} from "../../rules/session-rows";
import { watchSource } from "../../rules/watch-texts";
import { isRunOffered } from "../../run/offered";
import { trainingTexts } from "../../texts/texts";
import { MarkButton, MarkedNotice } from "../benchmarks/MarkButtons";
import { NotGoingNotice } from "../bookings/NotGoing";
import { PreparedClass } from "../bookings/PreparedClass";
import { correctTexts } from "../correct/words";
import { AfterSave } from "../entry/AfterSave";
import { texts as entryTexts } from "../entry/source";
import { ComparisonCard } from "./ComparisonCard";
import { EffortCard } from "./EffortCard";
import { PartContent } from "./PartContent";
import { useAwaitedWorkout } from "./Proposal";
import type { SessionRead } from "./readSession";
import { Scores } from "./Scores";
import { SessionHead } from "./SessionHead";
import { dateShown, muscleTexts, partWords, sessionTexts } from "./words";

type Tab = "seance-contenu" | "effort" | "corps";

export interface SessionViewProps extends SessionRead {
  /** The time zone of the phone. */
  zone: string;
}

/** The page of a session: Detail.cshtml. */
export function SessionView(props: SessionViewProps) {
  const { row, movements, comparisons, muscles, sensors, proposals, area, booking, zone } = props;
  useAwaitedWorkout(proposals.awaited);
  const [tab, setTab] = useState<Tab>("seance-contenu");
  const { session, parts, watch } = row;
  const { isPlanned, notes } = session;
  const today = useToday();
  const due = sessionRowIsDue(row, today);
  const name = sessionRowName(row, movements, partWords);
  const runs = isRunOffered(session, today);
  // The body has no tab when no muscle worked.
  const shown = tab === "corps" && !muscles ? "seance-contenu" : tab;
  const scores = sessionRowScores(row, movements, partWords);
  const about = (area !== null || notes !== null) && (
    <>
      {area !== null && <p className="muted">{sessionTexts("Detail.Area", area)}</p>}
      {notes !== null && <p className="muted prewrap">{notes}</p>}
    </>
  );
  return (
    <div className="stack">
      <BackTitle href={BACK} title={name} source={watch ? watchSource(watch.provider, watch.device) : undefined}>
        {sessionRowIsModified(row) && <Tag look="modified">{trainingTexts("Modified")}</Tag>}
      </BackTitle>
      {!isPlanned && (
        <PartTabs<Tab>
          name={sessionTexts("Detail.Sections")}
          parts={[
            { id: "seance-contenu", text: sessionTexts("Detail.Section.Content") },
            { id: "effort", text: sessionTexts("Detail.Section.Effort") },
            ...(muscles ? [{ id: "corps" as const, text: sessionTexts("Detail.Section.Body") }] : []),
          ]}
          shown={shown}
          onShow={setTab}
        />
      )}
      <SessionHead
        address={`/sessions/${session.id}`}
        due={due}
        date={dateShown(session.performedOn)}
        planned={isPlanned}
        copied={() => partTextCopied(partWords, session, movements, (part) => sessionRowDifferencesOf(row, part))}
      >
        {isPlanned && about}
      </SessionHead>
      <NotGoingNotice page={`/sessions/${session.id}`} />
      {booking && <PreparedClass booking={booking} session={session} />}
      <AfterSave sessionId={session.id} hidden={shown !== "seance-contenu"} />
      {shown === "seance-contenu" && (
        <Content id={isPlanned ? undefined : shown}>
          {!isPlanned && about && <div className="stack-sm">{about}</div>}
          {(scores.length > 0 || runs) && (
            <Scores scores={scores}>
              {runs && (
                <RunChip href={`#/sessions/${session.id}/run`} session={name} day={dateShown(session.performedOn)} />
              )}
            </Scores>
          )}
          <MarkedNotice sessionId={session.id} />
          {comparisons.map((view) => (
            <ComparisonCard key={view.partId} view={view} several={comparisons.length > 1} />
          ))}
          {parts.map((part) => (
            <PartContent key={part.id} part={part} row={row} movements={movements}>
              <MarkButton session={session} part={part} />
            </PartContent>
          ))}
          <div className="btn-row">
            {due && (
              <LinkButton icon="i-check" href={`#/sessions/${session.id}/edit`}>
                {correctTexts("Detail.Validate")}
              </LinkButton>
            )}
            <LinkButton icon="i-plus" href={`#/sessions/${session.id}/again`}>
              {entryTexts("Menu.Copy")}
            </LinkButton>
          </div>
        </Content>
      )}
      {shown === "effort" && <EffortCard id={shown} row={row} sensors={sensors} proposals={proposals} zone={zone} />}
      {shown === "corps" && muscles && (
        <div id={shown}>
          <MuscleCard bare title={muscleTexts("Muscles.Title")} {...muscleCardOf(muscles, "Muscles", muscleTexts)}>
            {`${sessionTexts("Muscles.Basis")} ${muscleTexts("Muscles.Source")}`}
          </MuscleCard>
        </div>
      )}
    </div>
  );
}

function Content({ id, children }: { id: string | undefined; children: ReactNode }) {
  return (
    <div className="stack" id={id}>
      {id && <h2 className="visually-hidden">{sessionTexts("Detail.Section.Content")}</h2>}
      {children}
    </div>
  );
}
