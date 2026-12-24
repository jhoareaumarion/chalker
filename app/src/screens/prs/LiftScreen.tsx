import { useToday } from "../../clock";
import { EmptyState } from "../../components/EmptyState";
import { useData } from "../../data/useData";
import { common } from "../../texts/texts";
import { LiftView } from "./LiftView";
import { readLift } from "./readers";

/** The page of a lift, at a rep count: « 1 », « 3 » or « 5 ». */
export function LiftScreen({ id, reps }: { id: string; reps: string }) {
  const lift = useData(readLift, id, reps, useToday());
  if (lift === undefined) return null;
  if (lift === null) return <EmptyState picture="i-info" level={1} title={common("Screen.None")} />;
  return <LiftView page={lift} repsHref={(n) => (n === 1 ? `#/lifts/${id}` : `#/lifts/${id}/${n}`)} />;
}
