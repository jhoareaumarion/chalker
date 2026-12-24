import { useToday } from "../../clock";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { LiftScreen } from "./LiftScreen";
import { readSaved } from "./recordReaders";
import { SavedNotice } from "./SavedNotice";

/** The page of a lift right after a record is saved (`?saved=` on the site): at its rep count, with what it means. */
function LiftSaved({ id, record }: { id: string; record: string }) {
  const today = useToday();
  const saved = useData(readSaved, id, record);
  if (saved === undefined) return null;
  return (
    <LiftScreen
      id={id}
      reps={String(saved?.record.reps ?? 1)}
      notice={saved && <SavedNotice {...saved} today={today} />}
    />
  );
}

export default page("/lifts/:id/saved/:record", LiftSaved);
