import { useEffect, useId, useState } from "react";
import { account, signOut } from "../../account/account";
import { backing } from "../../backup/automatically";
import { backups } from "../../backup/backup";
import { forgetPeppy } from "../../bookings/automatically";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Check } from "../../components/Check";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { SectionHead } from "../../components/SectionHead";
import { TextField } from "../../components/TextField";
import { forgetConnections } from "../../connections/connections";
import {
  BackupsKeptError,
  eraseEverything,
  KeyKeptError,
  readErasure,
  StillSignedInError,
  UnknownErasureError,
} from "../../data/erase";
import { useData } from "../../data/useData";
import { startAgain } from "../../logbook";
import { forgetReminders } from "../../reminders/reminders";
import { addedMovements, reports } from "../../reports/reports";
import { database } from "../../storage/storage";
import { useStore } from "../../store";
import { forgetSwitch } from "../../switch/switch";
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
  const who = useStore(account);
  const signedIn = who.state === "signed-in";
  const [word, setWord] = useState("");
  const { on, owner } = useStore(backing);
  /** They are of an account that is not the one signed in, which cannot erase them. */
  const others = who.state === "signed-in" && owner !== undefined && owner !== who.name;
  /** How many backups the homelab has; null as long as it has not said. */
  const [made, setMade] = useState<number | null>(null);
  const [eraseBackups, setEraseBackups] = useState(false);
  useEffect(() => {
    if (signedIn) void backing.list().then((all) => setMade(all?.length ?? null));
  }, [signedIn]);
  const [failed, setFailed] = useState<"Failed" | "Unknown" | "StillSignedIn" | "KeyKept" | "NotErased">();
  const erasable = signedIn && !others && (made === null ? on : made > 0);
  const { busy, run } = useAction();
  const right = word.trim().toUpperCase() === WORD;

  const erase = () =>
    run(async () => {
      setFailed(undefined);
      try {
        await eraseEverything(await database(), {
          eraseCopies: () => backups.eraseCopies(),
          backing,
          eraseBackups: erasable && eraseBackups,
          forgetReminders,
          forgetConnections: async () => {
            // One that fails does not keep the other.
            const ends = await Promise.allSettled([forgetConnections(), forgetPeppy()]);
            for (const end of ends) if (end.status === "rejected") throw end.reason;
          },
          signOut,
          forgetReports: () => {
            reports.forget();
            addedMovements.forget();
          },
        });
      } catch (error) {
        // The word stays: only try again.
        if (error instanceof StillSignedInError) return setFailed("StillSignedIn");
        if (error instanceof KeyKeptError) return setFailed("KeyKept");
        if (error instanceof BackupsKeptError) return setFailed("NotErased");
        setFailed(error instanceof UnknownErasureError ? "Unknown" : "Failed");
        setWord("");
        return;
      }
      forgetSwitch();
      startAgain();
    });

  return (
    <ConfirmDialog
      open
      // What has started cannot be stopped: the question stays until it is known how it ended.
      onClose={() => {
        if (busy) return;
        // The data is gone: there is no logbook to come back to.
        if (failed === "StillSignedIn" || failed === "KeyKept") {
          forgetSwitch();
          startAgain();
        } else onClose();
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
              {on && <li>{texts("Backups.Key")}</li>}
              {signedIn && <li>{texts("SignIn")}</li>}
            </ul>
          )}
        </Alert>
        <p>{texts("After")}</p>
      </div>
      {erasable && (
        <Check
          checked={eraseBackups}
          onChange={setEraseBackups}
          disabled={busy}
          hint={texts(made === 1 ? "Backups.Hint.One" : "Backups.Hint")}
        >
          {made === null ? texts("Backups") : texts(made === 1 ? "Backups.One" : "Backups.Other", String(made))}
        </Check>
      )}
      {others && <p>{texts("Backups.OtherAccount", owner)}</p>}
      {on && !signedIn && <p>{texts("Backups.SignedOut")}</p>}
      <TextField label={texts("Label", WORD)} hint={texts("Hint")} value={word} onChange={setWord} disabled={busy} />
    </ConfirmDialog>
  );
}
