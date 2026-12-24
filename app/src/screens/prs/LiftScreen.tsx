import type { ReactNode } from "react";
import { useToday } from "../../clock";
import { EmptyState } from "../../components/EmptyState";
import { ignoreAttempts } from "../../data/records";
import { useData } from "../../data/useData";
import { focusTitle } from "../../navigation";
import { database } from "../../storage/storage";
import { common } from "../../texts/texts";
import { LiftView } from "./LiftView";
import { readLift } from "./readers";
import { useAction } from "./useAction";

/** The page of a lift, at a rep count: « 1 », « 3 » or « 5 ». */
export function LiftScreen({ id, reps, notice }: { id: string; reps: string; notice?: ReactNode }) {
  const today = useToday();
  const lift = useData(readLift, id, reps, today);
  const { busy, run } = useAction();
  if (lift === undefined) return null;
  if (lift === null) return <EmptyState picture="i-info" level={1} title={common("Screen.None")} />;
  // The card goes: the focus returns to the title, as when the site loads the page again.
  const ignore = (of: number) =>
    run(async () => {
      await ignoreAttempts(await database(), id, of, today);
      focusTitle();
    });
  return (
    <LiftView
      page={lift}
      repsHref={(n) => (n === 1 ? `#/lifts/${id}` : `#/lifts/${id}/${n}`)}
      notice={notice}
      onIgnore={ignore}
      busy={busy}
    />
  );
}
