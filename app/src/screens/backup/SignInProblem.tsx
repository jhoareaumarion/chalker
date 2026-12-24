import type { Unfinished } from "../../account/useSignIn";
import { texts } from "../../backup/words";
import { Alert } from "../../components/Alert";

/** Why nobody is signed in. Leaving the sign-in page says nothing: the athlete knows. */
export function SignInProblem({
  end,
  refused,
}: {
  end: Unfinished;
  refused: "Refused.Note" | "Refused.Again" | "Refused.Restore";
}) {
  switch (end.end) {
    case "left":
      return null;
    case "offline":
      return (
        <Alert kind="error" icon="i-offline" role="alert" title={texts("Offline")}>
          <p>{texts("Offline.Note")}</p>
        </Alert>
      );
    case "unavailable":
      return (
        <Alert kind="error" role="alert" title={texts("Unavailable")}>
          <p>{texts("Unavailable.Note")}</p>
        </Alert>
      );
    case "refused":
      return (
        <Alert kind="error" role="alert" title={texts("Refused")}>
          <p>{texts(refused, end.name)}</p>
        </Alert>
      );
  }
}
