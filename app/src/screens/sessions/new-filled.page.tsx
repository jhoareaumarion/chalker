import { useState } from "react";
import { page } from "../../page";
import { Entry } from "../entry/Entry";
import { filledEntry } from "../entry/openEntry";

/** A new session that opens with its parts: `openFilledEntry`. */
function NewFilled() {
  const [asked] = useState(filledEntry);
  return <Entry asked={asked} />;
}

export default page("/sessions/new/filled", NewFilled);
