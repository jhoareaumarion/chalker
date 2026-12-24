import { useId, useState } from "react";
import { account, signOut } from "../../account/account";
import { backups } from "../../backup/backup";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { SectionHead } from "../../components/SectionHead";
import { TextField } from "../../components/TextField";
import { eraseEverything, readErasure, StillSignedInError, UnknownErasureError } from "../../data/erase";
import { useData } from "../../data/useData";
import { startAgain } from "../../logbook";
import { forgetReminders } from "../../reminders/reminders";
import { database } from "../../storage/storage";
import { useStore } from "../../store";
import eraseFr from "../../texts/erase.fr.json";
import { reader } from "../../texts/texts";
import { useAction } from "../prs/useAction";
import "./reset.css";

const texts = reader(eraseFr);

/** What is typed to confirm, in any case, the spaces around it ignored (Profile/Reset.cshtml.cs). */
const WORD = "EFFACER";

/** The last block of Profil (profile-reset.html), so that it is never beside a setting that is often changed. */
export function Reset() {
  const id = useId();
  const [asked, setAsked] = useState(false);
  return (
    <section className="stack-sm reset" aria-labelledby={id}>
      <SectionHead id={id} title={texts("Title")} />
      <Card gap="md">
        <p>{texts("Intro")}</p>
        <Button look="danger" block icon="i-trash" onClick={() => setAsked(true)}>
          {texts("Open")}
        </Button>
      </Card>
      {asked && <Question onClose={() => setAsked(false)} />}
    </section>
  );
}

/** One line of what goes; 0 and 1 take the singular. */
function counted(count: number, one: "Sessions" | "Records" | "Skills" | "Workouts" | "Nights" | "Movements") {
  return (
    <li>
      <strong className="num">{count}</strong> {texts(`${one}.${count > 1 ? "Other" : "One"}`)}
    </li>
  );
}

/** The counts, then the word (profile-reset-confirm.html). */
function Question({ onClose }: { onClose: () => void }) {
  const described = useId();
  const counts = useData(readErasure);
  const signedIn = useStore(account).state === "signed-in";
  const [word, setWord] = useState("");
  const [failed, setFailed] = useState<"Failed" | "Unknown" | "StillSignedIn">();
  const { busy, run } = useAction();
  const right = word.trim().toUpperCase() === WORD;

  const erase = () =>
    run(async () => {
      setFailed(undefined);
      try {
        await eraseEverything(await database(), () => backups.eraseCopies(), signOut, forgetReminders);
      } catch (error) {
        if (error instanceof StillSignedInError) return setFailed("StillSignedIn"); // the word stays: only try again
        setFailed(error instanceof UnknownErasureError ? "Unknown" : "Failed");
        setWord("");
        return;
      }
      startAgain();
    });

  return (
    <ConfirmDialog
      open
      // What has started cannot be stopped: the question stays until it is known how it ended.
      onClose={() => {
        if (busy) return;
        // The data is gone: there is no logbook to come back to.
        if (failed === "StillSignedIn") startAgain();
        else onClose();
      }}
      title={texts("Question")}
      describedBy={described}
      confirm={{
        text: texts("Submit"),
        look: "danger-solid",
        icon: "i-trash",
        disabled: !counts || !right,
        busy,
        onClick: erase,
      }}
    >
      {failed && (
        <Alert kind="error" role="alert" title={texts(failed)}>
          <p>{texts(`${failed}.Note`)}</p>
        </Alert>
      )}
      <div id={described} className="stack-sm reset-what">
        <Alert kind="warn" title={texts("Warning")}>
          {counts && (
            <ul className="stack-sm">
              {counted(counts.sessions, "Sessions")}
              {counted(counts.records, "Records")}
              {counted(counts.skills, "Skills")}
              {counts.workouts > 0 && counted(counts.workouts, "Workouts")}
              {counts.nights > 0 && counted(counts.nights, "Nights")}
              {counts.movements > 0 && counted(counts.movements, "Movements")}
              {counts.drafts.typed && <li>{texts("Draft")}</li>}
              {counts.drafts.run && <li>{texts("Run")}</li>}
              <li>{texts("Body")}</li>
              <li>{texts("Settings")}</li>
              {signedIn && <li>{texts("SignIn")}</li>}
            </ul>
          )}
        </Alert>
        <p>{texts("After")}</p>
      </div>
      <TextField label={texts("Label", WORD)} hint={texts("Hint")} value={word} onChange={setWord} disabled={busy} />
    </ConfirmDialog>
  );
}
