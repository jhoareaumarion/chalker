import { useEffect, useState } from "react";
import { backing } from "../../backup/automatically";
import type { BackupProblem } from "../../backup/phone";
import { texts as backupTexts } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { useStore } from "../../store";
import { texts } from "../../switch/words";
import { Progress } from "../backup/BackupProgress";
import { isHeldUp, PausedBackups } from "../backup/PausedBackups";
import { Screen } from "../import/CopyScreens";
import { Actions, SignedOut } from "./parts";

/** How many are asked for without a press: something may be noted while one is made, and it then holds not all. */
const BY_ITSELF = 2;

/**
 * The backup that the switch will name (6 and 6a). It is drawn as long as none holds the logbook as it is: the page goes on
 * by itself when one does. The phone makes it, the app closed or not.
 */
export function BackupStep({ onLater }: { onLater: () => void }) {
  const state = useStore(backing);
  const { running, failed, last } = state;
  const [former] = useState(last !== undefined);
  const title = texts(former ? "Backup.New" : "Backup");
  const [asked, setAsked] = useState(0);
  const waits = failed === "signed-out" || isHeldUp(failed);
  /** What failed before this page came says nothing of now. */
  const byItself = !running && !waits && asked < BY_ITSELF && (asked === 0 || !failed);

  useEffect(() => {
    if (!byItself) return;
    // Let the page look first at the one that has just ended.
    const wait = setTimeout(
      () => {
        setAsked(asked + 1);
        void backing.now();
      },
      asked === 0 ? 0 : 1000,
    );
    return () => clearTimeout(wait);
  }, [byItself, asked]);

  if (running || byItself) {
    return (
      <Screen title={title}>
        <Progress step={running ?? { done: 0, total: 0 }} />
        <p className="muted">{texts("Backup.Close")}</p>
        <ActionBar>
          <Button look="ghost" onClick={onLater}>
            {texts("Later")}
          </Button>
        </ActionBar>
      </Screen>
    );
  }
  if (failed === "signed-out") {
    return <SignedOut title={title} onLater={onLater} onSignedIn={() => void backing.refresh()} />;
  }
  if (isHeldUp(failed)) {
    return (
      <Screen title={title}>
        <PausedBackups />
        <p>{texts("Backup.Waits")}</p>
        <ActionBar>
          <Button look="ghost" onClick={onLater}>
            {texts("Later")}
          </Button>
        </ActionBar>
      </Screen>
    );
  }
  return (
    <Screen title={title}>
      <Alert
        kind="error"
        role="alert"
        title={backupTexts("NotMade")}
        {...(failed === "offline" && { icon: "i-offline" })}
      >
        <p>{whyNot(failed ?? "failed")}</p>
      </Alert>
      <p>{texts("Backup.Waits")}</p>
      <Actions onLater={onLater}>
        <Button look="primary" onClick={() => void backing.now()}>
          {texts("Again")}
        </Button>
      </Actions>
    </Screen>
  );
}

type Failure = Exclude<BackupProblem, "signed-out" | "no-key" | "other-account" | "other-phone">;

const whyNot = (failed: Failure) =>
  [
    backupTexts(`NotMade.${failed}`),
    failed === "refused" ? texts("Backup.Contact") : null,
    failed === "offline" || failed === "cut" ? texts("Backup.Kept") : null,
  ]
    .filter(Boolean)
    .join(" ");
