import { useEffect, useRef, useState } from "react";
import { aboutPhone, account } from "../../account/account";
import { AccountRefused, SignInAlert } from "../../account/SignInScreens";
import { useSignIn } from "../../account/useSignIn";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { ErrorMessage } from "../../components/ErrorMessage";
import { TextArea } from "../../components/TextArea";
import { TextField } from "../../components/TextField";
import { BACK, focusTitle, useBack } from "../../navigation";
import { diagnosisOf } from "../../reports/diagnosis";
import { readFacts } from "../../reports/facts";
import { DESCRIPTION_MAX_LENGTH, type Draft, descriptionOf, TITLE_MAX_LENGTH, titleOf } from "../../reports/queue";
import { reports } from "../../reports/reports";
import { newId } from "../../storage/ids";
import { useStore } from "../../store";
import "./report.css";
import { Waiting } from "./Waiting";
import { texts } from "./words";

type End = "sent" | "offline" | "too-many" | "failed" | "not-member" | null;

const empty = (movement: string): Draft => ({
  id: newId(),
  title: movement && texts("Movement.Title", movement),
  description: movement && texts("Movement.Description", movement),
  diagnosis: false,
});

/** « Signaler un bug » (BugReport.cshtml). `movement` fills it in, to propose one that the athlete added. */
export function ReportScreen({ movement = "" }: { movement?: string }) {
  const signedIn = useStore(account);
  const waiting = useStore(reports.waiting).length;
  const [draft, setDraft] = useState(() => reports.draft(movement) ?? empty(movement));
  const [end, setEnd] = useState<End>(null);
  const [refused, setRefused] = useState({ title: false, description: false });
  const [busy, setBusy] = useState(false);
  const [diagnosis, setDiagnosis] = useState<string | null>(null);
  const [shown, setShown] = useState(false);
  const form = useRef<HTMLFormElement>(null);
  const signIn = useSignIn(() => {});
  useBack(signIn.unfinished?.end === "refused", signIn.forget);

  // Made once: what is shown is what is sent.
  const wanted = shown || draft.diagnosis;
  useEffect(() => {
    if (!wanted || diagnosis !== null) return;
    let onScreen = true;
    void readFacts().then((facts) => onScreen && setDiagnosis(diagnosisOf(facts)));
    return () => {
      onScreen = false;
    };
  }, [wanted, diagnosis]);

  if (signIn.unfinished?.end === "refused") {
    return (
      <AccountRefused
        account={signIn.unfinished}
        busy={signIn.busy}
        onBack={signIn.forget}
        onAnother={() => void signIn.start(true)}
      />
    );
  }

  const change = (now: Partial<Draft>) => {
    const next = { ...draft, ...now, id: newId() };
    setDraft(next);
    reports.keepDraft(next, movement);
    setEnd(null);
    // What was refused is no longer said of a field that changes.
    setRefused(({ title, description }) => ({
      title: title && now.title === undefined,
      description: description && now.description === undefined,
    }));
  };

  const send = async () => {
    if (signedIn.state !== "signed-in") return;
    const title = titleOf(draft.title);
    const description = descriptionOf(draft.description);
    const wrong = {
      title: title.length === 0 || title.length > TITLE_MAX_LENGTH,
      description: description.length === 0 || description.length > DESCRIPTION_MAX_LENGTH,
    };
    setRefused(wrong);
    setEnd(null);
    if (wrong.title || wrong.description) {
      form.current?.querySelector<HTMLElement>(wrong.title ? "input" : "textarea")?.focus();
      return;
    }
    setBusy(true);
    try {
      let added = "";
      if (draft.diagnosis) {
        added = diagnosis ?? diagnosisOf(await readFacts());
        setDiagnosis(added);
      }
      const outcome = await reports.send({
        id: draft.id,
        title,
        description,
        diagnosis: added,
        account: signedIn.name,
        about: await aboutPhone(),
      });
      // Ended: the screen says to sign in, and the text stays.
      if (outcome === "signed-out") return;
      if (outcome === "sent" || outcome === "offline") {
        reports.dropDraft(movement);
        setDraft(empty(""));
        setShown(false);
        setDiagnosis(null);
      }
      setEnd(outcome);
      scrollTo(0, 0);
      focusTitle();
    } catch {
      setEnd("failed");
    } finally {
      setBusy(false);
    }
  };

  const signedOut = signedIn.state === "signed-out";
  return (
    <div className="stack">
      <BackTitle href={BACK} backName={texts("Back")} title={texts("Title")} />
      {end === "sent" && (
        <Alert kind="success" role="status">
          {texts("Sent")}
        </Alert>
      )}
      {end === "offline" && waiting > 0 && (
        <Alert icon="i-offline" role="status">
          {texts("Waiting.Offline")}
        </Alert>
      )}
      {signedOut && signIn.unfinished && <SignInAlert end={signIn.unfinished.end} />}
      {signedOut && (
        <Alert title={texts("Account.Title")}>
          <p>{texts("Account.Note")}</p>
        </Alert>
      )}
      <Waiting />
      <form
        ref={form}
        className="card stack"
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          if (signedOut) {
            reports.keepDraft(draft, movement);
            void signIn.start();
          } else if (!busy) void send();
        }}
      >
        <p className="hint">{texts("Notice")}</p>
        {(end === "failed" || end === "too-many" || end === "not-member") && (
          <div role="alert">
            <ErrorMessage id="report-error">
              {texts(end === "failed" ? "Error.Send" : end === "too-many" ? "Error.TooMany" : "Error.NotMember")}
            </ErrorMessage>
          </div>
        )}
        <TextField
          label={texts("Field.Title")}
          value={draft.title}
          onChange={(title) => change({ title })}
          maxLength={TITLE_MAX_LENGTH}
          error={refused.title ? texts("Error.Title", String(TITLE_MAX_LENGTH)) : undefined}
        />
        <TextArea
          label={texts("Field.Description")}
          hint={texts("Field.Description.Hint")}
          value={draft.description}
          onChange={(description) => change({ description })}
          rows={8}
          maxLength={DESCRIPTION_MAX_LENGTH}
          error={refused.description ? texts("Error.Description", String(DESCRIPTION_MAX_LENGTH)) : undefined}
        />
        <Check checked={draft.diagnosis} onChange={(diagnosis) => change({ diagnosis })} hint={texts("Diagnosis.Hint")}>
          {texts("Diagnosis.Add")}
        </Check>
        <Button look="ghost" block onClick={() => setShown(!shown)}>
          {texts(shown ? "Diagnosis.Hide" : "Diagnosis.Show")}
        </Button>
        {shown && diagnosis !== null && (
          <section aria-label={texts("Diagnosis.Content")}>
            <pre className="report-diagnosis small">{diagnosis}</pre>
          </section>
        )}
        <Button type="submit" look="primary" block busy={busy || signIn.busy} disabled={signedIn.state === "opening"}>
          {texts(signedOut ? "SignIn" : "Send")}
        </Button>
      </form>
    </div>
  );
}
