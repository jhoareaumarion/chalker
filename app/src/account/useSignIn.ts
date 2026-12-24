import { useState } from "react";
import { focusTitle } from "../navigation";
import { type SignInEnd, signIn } from "./account";

/** A sign-in that did not end with somebody signed in. */
export type Unfinished = Exclude<SignInEnd, { end: "signed-in" }>;

/** What a screen shows of a sign-in: that it is under way, then why nobody is signed in. */
export function useSignIn(onSignedIn: () => void) {
  const [busy, setBusy] = useState(false);
  const [unfinished, setUnfinished] = useState<Unfinished | null>(null);
  const start = async (another = false) => {
    setBusy(true);
    const ended = await signIn({ another });
    setBusy(false);
    if (ended.end === "signed-in") {
      setUnfinished(null);
      return onSignedIn();
    }
    setUnfinished(ended);
    // What is said is at the top, and the button that was pressed at the bottom, or gone.
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  return { busy, unfinished, start, forget: () => setUnfinished(null) };
}
