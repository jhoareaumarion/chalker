import { useEffect, useRef, useState } from "react";
import { useSignIn } from "../../account/useSignIn";
import { backing } from "../../backup/automatically";
import type { Progress } from "../../backup/phone";
import { eraseText, failureNote, isPaused, lateText, megabytes, texts } from "../../backup/words";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Check } from "../../components/Check";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { Count } from "../../components/Count";
import { ErrorMessage } from "../../components/ErrorMessage";
import { Icon } from "../../components/Icon";
import { LinkButton } from "../../components/LinkButton";
import { List } from "../../components/List";
import { ProgressBar } from "../../components/ProgressBar";
import { Row } from "../../components/Row";
import { BACK, back, focusTitle } from "../../navigation";
import { page } from "../../page";
import { moment } from "../../site-copy/words";
import { useStore } from "../../store";
import { SignInProblem } from "./SignInProblem";

/** The backups that are on (4 to 4e of sauvegarde-ecrans.html). */
function Backups() {
  const state = useStore(backing);
  const signIn = useSignIn(() => {});
  const [turningOff, setTurningOff] = useState(false);
  const [takingOver, setTakingOver] = useState(false);
  const { last, failed, running, late, made } = state;
  const paused = failed === "signed-out";
  const noKey = failed === "no-key";
  const others = failed === "other-account";
  const failure = running ? null : failureNote(state);
  const warning = late && !running && !isPaused(failed) ? lateText(state) : null;

  useEffect(() => {
    void backing.list(); // what is shown as the last one follows it
    return backing.seen;
  }, []);
  // Turned off here: nothing is left to show. The question closes first, or back would only close it.
  const { on } = state;
  const wasOn = useRef(on);
  useEffect(() => {
    if (turningOff) return;
    if (wasOn.current && !on) back();
    wasOn.current = on;
  }, [on, turningOff]);
  // The button that was pressed gives its place to the progress, and comes back.
  const wasRunning = useRef(false);
  useEffect(() => {
    if (wasRunning.current !== (running !== undefined) && document.activeElement === document.body) focusTitle();
    wasRunning.current = running !== undefined;
  }, [running]);

  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Backups")} />
      {made && <Alert kind="success" role="status" title={texts("Made")} />}
      {paused && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{[texts("Paused.Note"), last && texts("Paused.There")].filter(Boolean).join(" ")}</p>
          <div className="title-row">
            <Button small busy={signIn.busy} onClick={() => void signIn.start(signIn.unfinished?.end === "refused")}>
              {texts("SignIn")}
            </Button>
          </div>
        </Alert>
      )}
      {others && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{texts("OtherAccount.Note", state.owner ?? "")}</p>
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
      {(paused || others) && signIn.unfinished && <SignInProblem end={signIn.unfinished} refused="Refused.Again" />}
      {noKey && (
        <Alert kind="warn" title={texts("Paused")}>
          <p>{texts("NoKey.Note")}</p>
          <div className="title-row">
            <LinkButton small href="#/profile/backups/key">
              {texts("NoKey.Type")}
            </LinkButton>
          </div>
        </Alert>
      )}
      {failure && (
        <Alert kind="error" role="alert" title={texts("NotMade")} {...(failed === "offline" && { icon: "i-offline" })}>
          <p>{failure}</p>
        </Alert>
      )}
      {warning && (
        <Alert kind="warn" title={warning.title}>
          <p>{warning.note}</p>
        </Alert>
      )}
      {running ? (
        <Running step={running} />
      ) : (
        <Card gap="sm">
          <dl className="stack-sm">
            <div className="title-row">
              <dt className="muted small">{texts("Last")}</dt>
              <dd>
                <strong>{last ? moment(last.receivedAt) : texts("Last.None")}</strong>
              </dd>
            </div>
          </dl>
          <p className="muted small">{texts("When")}</p>
        </Card>
      )}
      {!running && !isPaused(failed) && (
        <Button block onClick={() => void backing.now()}>
          {texts("Now")}
        </Button>
      )}
      <List>
        <Row href="#/profile/backups/key" start={<Icon name="i-lock" />} title={texts("SeeKey")} />
        <Row href="#/restore" start={<Icon name="i-copy" />} title={texts("Restore")} />
      </List>
      <Button block look="danger" onClick={() => setTurningOff(true)}>
        {texts("TurnOff")}
      </Button>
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
      {turningOff && <TurnOff others={others} onClose={() => setTurningOff(false)} />}
    </div>
  );
}

function Running({ step }: { step: Progress }) {
  const { done, total } = megabytes(step);
  const known = step.total > 0;
  return (
    <Card gap="sm">
      <div className="title-row">
        <p>
          <strong>{texts("Running")}</strong>
        </p>
        {known && <Count>{texts("Running.Count", done, total)}</Count>}
      </div>
      {known ? (
        <ProgressBar value={step.done} max={step.total} name={texts("Running.Name", done, total)} />
      ) : (
        <progress className="progress-bar" aria-label={texts("Running.Preparing")} />
      )}
      <p className="muted small">{texts("Running.Note")}</p>
    </Card>
  );
}

/** `others`: another account is signed in, which cannot erase them. */
function TurnOff({ others, onClose }: { others: boolean; onClose: () => void }) {
  const [count, setCount] = useState<number | null>(null);
  const [erase, setErase] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    void backing.list().then((all) => setCount(all?.length ?? null));
  }, []);
  const turnOff = async () => {
    setBusy(true);
    setFailed(false);
    try {
      await backing.turnOff(erase);
      onClose();
    } catch {
      setBusy(false);
      setFailed(true);
      void backing.list().then((all) => setCount(all?.length ?? null));
    }
  };
  return (
    <ConfirmDialog
      open
      onClose={() => busy || onClose()}
      title={texts("TurnOff.Ask")}
      confirm={{ text: texts("TurnOff.Do"), look: "danger-solid", busy, onClick: () => void turnOff() }}
    >
      <p>{texts("TurnOff.Note")}</p>
      {!others && count !== 0 && (
        <Check
          checked={erase}
          onChange={setErase}
          disabled={busy}
          hint={texts(count === 1 ? "TurnOff.Erase.Hint.One" : "TurnOff.Erase.Hint")}
        >
          {eraseText(count)}
        </Check>
      )}
      <div role="alert">{failed && <ErrorMessage id="turn-off-error">{texts("TurnOff.Failed")}</ErrorMessage>}</div>
    </ConfirmDialog>
  );
}

export default page("/profile/backups", Backups);
