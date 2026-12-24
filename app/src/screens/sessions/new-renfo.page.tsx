import { useState } from "react";
import { page } from "../../page";
import { newStepsEntry } from "../../rules/steps-flow";
import { Entry } from "../entry/Entry";
import { RENFO_ENTRY } from "../entry/openEntry";

/** « Renfo libre ». */
function NewRenfo() {
  const [asked] = useState(() => newStepsEntry(true));
  return <Entry asked={asked} />;
}

export default page(RENFO_ENTRY, NewRenfo);
