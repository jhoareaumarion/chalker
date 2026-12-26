import { useState } from "react";
import { useSignIn } from "../../account/useSignIn";
import { backing } from "../../backup/automatically";
import type { BackupProblem } from "../../backup/phone";
import { texts } from "../../backup/words";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { LinkButton } from "../../components/LinkButton";
import { useStore } from "../../store";
import { SignInProblem } from "./SignInProblem";

/** Another account, another phone, a lost key: only the athlete ends it. */
export const isHeldUp = (failed: BackupProblem | undefined): failed is "other-account" | "other-phone" | "no-key" =>
  failed === "other-account" || failed === "other-phone" || failed === "no-key";

/** Why the backups are paused, with the button that ends it; nothing for a sign-in that has ended. */
export function PausedBackups() {
  const { failed, owner, running } = useStore(backing);
  const signIn = useSignIn(() => {});
  const [takingOver, setTakingOver] = useState(false);
  return (
    <>
      {failed === "other-account" && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{texts("OtherAccount.Note", owner ?? "")}</p>
          <div className="title-row">
            <Button small busy={signIn.busy} onClick={() => void signIn.start(true)}>
              {texts("Another")}
            </Button>
          </div>
        </Alert>
      )}
      {failed === "other-phone" && !running && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{texts("OtherPhone.Note")}</p>
          <div className="title-row">
            <Button small onClick={() => setTakingOver(true)}>
              {texts("OtherPhone.TakeOver")}
            </Button>
          </div>
        </Alert>
      )}
      {failed === "other-account" && signIn.unfinished && (
        <SignInProblem end={signIn.unfinished} refused="Refused.Again" />
      )}
      {failed === "no-key" && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{texts("NoKey.Note")}</p>
          <div className="title-row">
            <LinkButton small href="#/profile/backups/key">
              {texts("NoKey.Type")}
            </LinkButton>
          </div>
        </Alert>
      )}
      <ConfirmDialog
        open={takingOver}
        onClose={() => setTakingOver(false)}
        title={texts("OtherPhone.Ask")}
        confirm={{
          text: texts("OtherPhone.TakeOver"),
          look: "primary",
          onClick: () => {
            setTakingOver(false);
            void backing.takeOver().catch(() => backing.refresh());
          },
        }}
      >
        <p>{texts("OtherPhone.Ask.Note")}</p>
      </ConfirmDialog>
    </>
  );
}
