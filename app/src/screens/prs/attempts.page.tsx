import { useEffect } from "react";
import { useToday } from "../../clock";
import { BackTitle } from "../../components/BackTitle";
import { useData } from "../../data/useData";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import { AttemptsView } from "./AttemptsView";
import { readAttempts } from "./readers";
import { texts } from "./words";

function Attempts() {
  const attempts = useData(readAttempts, useToday());
  const nothing = attempts !== undefined && attempts.cards.length === 0 && attempts.retests.length === 0;
  // With nothing to show the site sends back to the home page.
  useEffect(() => {
    if (nothing) open("/");
  }, [nothing]);
  return attempts ? <AttemptsView {...attempts} /> : <BackTitle href={BACK} title={texts("Try.Title")} />;
}

export default page("/prs/attempts", Attempts);
