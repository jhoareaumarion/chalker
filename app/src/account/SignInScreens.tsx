import { ActionBar } from "../components/ActionBar";
import { Alert } from "../components/Alert";
import { Button } from "../components/Button";
import accountFr from "../texts/account.fr.json";
import { reader } from "../texts/texts";
import type { Unfinished } from "./useSignIn";

// What the screens that sign in share (carnet-du-site-ecrans.html, 2b to 2e).

export const accountTexts = reader(accountFr);

/** Why nobody is signed in, under the title. A refused account has a screen of its own. */
export function SignInAlert({ end }: { end: "offline" | "left" | "unavailable" }) {
  switch (end) {
    case "offline":
      return (
        <Alert kind="error" icon="i-offline" role="alert" title={accountTexts("Offline")}>
          <p>{accountTexts("Offline.Note")}</p>
        </Alert>
      );
    case "left":
      return (
        <Alert role="status" title={accountTexts("Left")}>
          <p>{accountTexts("Left.Note")}</p>
        </Alert>
      );
    case "unavailable":
      return (
        <Alert kind="error" role="alert" title={accountTexts("Unavailable")}>
          <p>{accountTexts("Unavailable.Note")}</p>
        </Alert>
      );
  }
}

export interface AccountRefusedProps {
  account: Extract<Unfinished, { end: "refused" }>;
  busy: boolean;
  onBack: () => void;
  onAnother: () => void;
}

/** In place of the screen that signed in: the account is not in the group (ADR 0051). */
export function AccountRefused({ account, busy, onBack, onAnother }: AccountRefusedProps) {
  return (
    <div className="stack">
      <div className="stack-sm">
        <h1>{accountTexts("Refused")}</h1>
        <p>{accountTexts("Refused.Note", account.name)}</p>
      </div>
      <p>{accountTexts("Refused.Contact")}</p>
      <ActionBar>
        <Button look="ghost" onClick={onBack}>
          {accountTexts("Back")}
        </Button>
        <Button look="primary" busy={busy} onClick={onAnother}>
          {accountTexts("Another")}
        </Button>
      </ActionBar>
    </div>
  );
}
