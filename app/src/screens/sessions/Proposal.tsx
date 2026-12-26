import { useEffect, useState } from "react";
import { Alert } from "../../components/Alert";
import { WatchOffer } from "../../components/WatchOffer";
import { readings } from "../../readings/automatically";
import { watchSource, watchSpokenTime } from "../../rules/watch-texts";
import { workoutViewOf } from "../../rules/workout-view";
import { sessionInProgress } from "../../sessionInProgress";
import { database } from "../../storage/storage";
import { common, trainingTexts } from "../../texts/texts";
import { sportName } from "../run/words";
import { ignoreWorkout, linkWorkout, type ShownWorkout } from "./watchData";
import { sessionTexts } from "./words";

/** The workout of a done session may still arrive: the watch is asked, unless it was a moment ago or a run goes on. */
export function useAwaitedWorkout(awaited: boolean) {
  useEffect(() => {
    if (awaited && sessionInProgress.get() === null) void readings.awaited("polar").catch(() => {});
  }, [awaited]);
}

export interface ProposalProps {
  workout: ShownWorkout;
  sessionId: string;
  zone: string;
  /** On a card of the list, what its session is called: the buttons are then heard with it. */
  onCardOf?: string;
  /** Under the buttons, on the page of the session. */
  children?: React.ReactNode;
}

/** « Séance Polar de 18 h 05, 52 min : l’associer ? », on a card or on the page of the session. */
export function Proposal({ workout, sessionId, zone, onCardOf, children }: ProposalProps) {
  const [failed, setFailed] = useState(false);
  const { start, minutes } = workoutViewOf(workout, zone);
  const source = watchSource(workout.provider, workout.device);
  const time = watchSpokenTime(trainingTexts, start);
  const { averageHeartRate } = workout;
  const onCard = onCardOf !== undefined;
  const answer = async (write: typeof linkWorkout) => {
    setFailed(false);
    try {
      await write(await database(), workout.id, sessionId);
    } catch {
      setFailed(true);
    }
  };
  return (
    <>
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      <WatchOffer
        onCard={onCard}
        question={sessionTexts("Watch.Offer", source, time, String(minutes))}
        {...(!onCard && {
          note: [
            sportName(workout.sport),
            ...(averageHeartRate === null ? [] : [sessionTexts("Watch.Average", String(averageHeartRate))]),
          ].join(" · "),
        })}
        {...(onCard && { linkName: sessionTexts("Watch.Offer.Link.Label", source, time, onCardOf) })}
        ignoreName={sessionTexts("Watch.Offer.Ignore.Label", source, time)}
        onLink={() => void answer(linkWorkout)}
        onIgnore={() => void answer(ignoreWorkout)}
      >
        {children}
      </WatchOffer>
    </>
  );
}
