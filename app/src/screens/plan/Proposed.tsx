import { useEffect, useState } from "react";
import { openInPlace } from "../../navigation";
import type { StepsEntry } from "../../rules/steps-flow";
import { Entry } from "../entry/Entry";

/** As it was when it was opened: the data and the day move on while it is adjusted. */
export function Opened({ asked }: { asked: StepsEntry }) {
  const [first] = useState(asked);
  return <Entry asked={first} />;
}

/** A proposal whose lifts make no session: back to their choice. */
export function Refused({ choice }: { choice: string }) {
  useEffect(() => {
    openInPlace((address) => address.startsWith("/sessions/plan/"), choice);
  }, [choice]);
  return null;
}
