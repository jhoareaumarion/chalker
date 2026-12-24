import { useId, useState } from "react";
import { BackTitle } from "../../components/BackTitle";
import { ChoiceGroup } from "../../components/ChoiceGroup";
import { Icon } from "../../components/Icon";
import { MuscleCard } from "../../components/MuscleCard";
import type { MuscleIntensities } from "../../components/MuscleMap";
import { MOVEMENT_CATALOGUE_MUSCLES as MUSCLES } from "../../rules/movement-catalogue-rules";
import { muscleCardOf } from "../../rules/muscle-card";
import { MUSCLE_FATIGUE_THRESHOLDS } from "../../rules/muscle-fatigue";
import {
  type MuscleReview,
  type MuscleReviewWorkedSession,
  muscleReviewProvisional,
  musclesModelUntouched,
} from "../../rules/muscle-review";
import { muscleVolumeLevels } from "../../rules/muscle-volume";
import { sessionDateHeading } from "../../rules/session-date";
import { sessionMusclesLevels } from "../../rules/session-muscles";
import musclesFr from "../../texts/muscles.fr.json";
import { reader } from "../../texts/texts";
import { skillPageTexts } from "../skills/texts";

const texts = reader<string>(musclesFr);
const text = (key: string) => texts(key);

/** Muscles/Index.cshtml: the volume and the estimated fatigue of each muscle, and the sessions that explain them. */
export function MuscleReviewView({ review }: { review: MuscleReview }) {
  const volumeId = useId();
  const fatigueId = useId();
  const byMuscleId = useId();
  const volume = muscleVolumeLevels(review.volume, MUSCLES);
  const fatigue = sessionMusclesLevels(review.fatigue, MUSCLE_FATIGUE_THRESHOLDS, MUSCLES);
  const volumeCard = muscleCardOf(
    volume ?? { principal: [], secondary: [], support: [] },
    "Volume",
    text,
    musclesModelUntouched(volume, MUSCLES),
  );
  const fatigueCard = fatigue && muscleCardOf(fatigue, "Fatigue", text);
  return (
    <div className="stack-lg">
      <BackTitle href="#/" backName={texts("Review.Back")} title={texts("Review.Title")} />
      {!review.hasSessions ? (
        <section className="card stack-sm" aria-labelledby={volumeId}>
          <h2 id={volumeId}>{texts("Volume.Title")}</h2>
          <p className="muted">{texts("Review.NoSession")}</p>
        </section>
      ) : (
        <>
          <p>{texts("Review.Intro")}</p>
          {muscleReviewProvisional(review) && (
            <p className="card">
              <span className="tag">{texts("Review.Provisional")}</span>{" "}
              {texts("Review.ProvisionalDays", String(review.historyDays))}
            </p>
          )}
          <MuscleCard
            title={texts("Volume.Title")}
            palette="volume"
            muscles={volumeCard.muscles as MuscleIntensities}
            levels={volumeCard.levels}
          >
            {texts("Volume.Source")}
          </MuscleCard>
          {fatigueCard ? (
            <MuscleCard
              title={texts("Fatigue.Title")}
              muscles={fatigueCard.muscles as MuscleIntensities}
              levels={fatigueCard.levels}
            >
              {texts("Fatigue.Source")}
            </MuscleCard>
          ) : (
            <section className="card stack-sm" aria-labelledby={fatigueId}>
              <h2 id={fatigueId}>{texts("Fatigue.Title")}</h2>
              <p className="muted">{texts("Fatigue.None")}</p>
            </section>
          )}
          <section className="stack-sm" aria-labelledby={byMuscleId}>
            <h2 id={byMuscleId}>{texts("ByMuscle.Title")}</h2>
            <p className="muted small">{texts("ByMuscle.Hint")}</p>
            <div className="choice-groups">
              {MUSCLES.map((muscle) => (
                <Worked key={muscle} muscle={muscle} sessions={review.worked[muscle] ?? []} />
              ))}
            </div>
          </section>
        </>
      )}
      <p>
        <a className="text-link" href="#/skills/evidence">
          {skillPageTexts("Evidence.Link")} <Icon name="i-chevron" small />
        </a>
      </p>
    </div>
  );
}

function Worked({ muscle, sessions }: { muscle: string; sessions: readonly MuscleReviewWorkedSession[] }) {
  const [open, setOpen] = useState(false);
  return (
    <ChoiceGroup name={texts(`Muscle.${muscle}`)} count={sessions.length} open={open} onToggle={setOpen}>
      {sessions.length === 0 ? (
        <li className="muted small">{texts("ByMuscle.None")}</li>
      ) : (
        sessions.map((session) => (
          <li key={session.id}>
            <a href={`#/sessions/${session.id}`}>
              {sessionDateHeading(session.performedOn, "dddd d MMMM yyyy", session.performedAt)}
            </a>
            <ul>
              {session.movements.map((movement) => (
                <li key={movement.name}>
                  <strong>{movement.name}</strong>{" "}
                  <span className="muted small">
                    {texts(movement.principal ? "ByMuscle.Principal" : "ByMuscle.Secondary")}
                  </span>
                </li>
              ))}
            </ul>
          </li>
        ))
      )}
    </ChoiceGroup>
  );
}
