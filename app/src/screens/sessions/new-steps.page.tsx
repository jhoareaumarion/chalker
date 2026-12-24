import { useState } from "react";
import { page } from "../../page";
import { newStepsEntry } from "../../rules/steps-flow";
import { Entry } from "../entry/Entry";
import { ENTRY } from "../entry/openEntry";

/** « WOD libre ». */
function NewSteps() {
  const [asked] = useState(() => newStepsEntry(false));
  return <Entry asked={asked} />;
}

export default page(ENTRY, NewSteps);
