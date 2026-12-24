import { useEffect } from "react";
import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { ignoreAttempts } from "../../data/records";
import { useData } from "../../data/useData";
import { BACK, focusTitle, open } from "../../navigation";
import { page } from "../../page";
import { database } from "../../storage/storage";
import { AttemptsView } from "./AttemptsView";
import { readAttempts } from "./readers";
import { useAction } from "./useAction";
import { texts } from "./words";

function Attempts() {
  const today = useToday();
  const attempts = useData(readAttempts, today);
  const { busy, run } = useAction();
  const nothing = attempts !== undefined && attempts.cards.length === 0 && attempts.retests.length === 0;
  // With nothing to show the site sends back to the home page.
  useEffect(() => {
    if (nothing) open("/");
  }, [nothing]);
  // The card goes: the focus returns to the title, as when the site loads the page again.
  const ignore = (liftId: string) =>
    run(async () => {
      await ignoreAttempts(await database(), liftId, null, today);
      focusTitle();
    });
  return attempts ? (
    <AttemptsView {...attempts} onIgnore={ignore} busy={busy} />
  ) : (
    <BackTitle href={BACK} title={texts("Try.Title")} />
  );
}

export default page("/prs/attempts", Attempts);
