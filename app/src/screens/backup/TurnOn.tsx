import { type ReactNode, useEffect, useState } from "react";
import { account } from "../../account/account";
import { useSignIn } from "../../account/useSignIn";
import { backing } from "../../backup/automatically";
import { phone } from "../../backup/phone";
import { groupsOf, newRecoveryKey, type RecoveryKey } from "../../backup/recovery-key";
import { texts } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { Icon, type IconName } from "../../components/Icon";
import { BACK, focusTitle, useBack } from "../../navigation";
import { CheckKey } from "./CheckKey";
import { RecoveryKeyCard } from "./RecoveryKeyCard";
import { SignInProblem } from "./SignInProblem";

export interface TurnOnProps {
  /** The way out: « Continuer sans sauvegarde », or « Annuler » from Profil. */
  without: string;
  onWithout: () => void;
  /** Before the first backup starts: what it is to hold must be there. */
  prepare?: () => Promise<void>;
  onTurnedOn: () => void;
}

/** From the offer to the key that was checked (1 and 2 of sauvegarde-ecrans.html). Nothing is sent before its end. */
export function TurnOn({ without, onWithout, prepare, onTurnedOn }: TurnOnProps) {
  const [step, setStep] = useState<"offer" | "key" | "check">("offer");
  const [key, setKey] = useState<RecoveryKey | null>(null);
  const [kept, setKept] = useState(false);
  const [unkept, setUnkept] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const signIn = useSignIn(() => void showKey());

  const go = (next: typeof step) => {
    setStep(next);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  const showKey = async () => {
    setBusy(true);
    setFailed(false);
    try {
      const { key } = await phone.setUpKey({ candidate: newRecoveryKey(), title: texts("Unlock") });
      setKey(key as RecoveryKey);
      go("key");
    } catch (error) {
      // Left in the window of Android, which has said why it was there.
      if ((error as { code?: string }).code !== "locked") setFailed(true);
    }
    setBusy(false);
  };
  const toTheOffer = () => {
    setKey(null);
    setKept(false);
    setUnkept(false);
    void phone.hideKey();
    go("offer");
  };
  const turnOn = async () => {
    setBusy(true);
    try {
      await prepare?.();
      await backing.turnOn();
      onTurnedOn();
    } catch {
      toTheOffer();
      setFailed(true);
    }
    setBusy(false);
  };
  useBack(step !== "offer", () => (step === "check" ? go("key") : toTheOffer()));
  // Android may take pictures again.
  useEffect(() => () => void phone.hideKey().catch(() => {}), []);

  const wayOut = (
    <Button look="ghost" disabled={busy} onClick={onWithout}>
      {without}
    </Button>
  );

  if (key && step === "check") {
    return <CheckKey groups={groupsOf(key)} busy={busy} onBack={() => go("key")} onChecked={() => void turnOn()} />;
  }
  if (key && step === "key") {
    return (
      <div className="stack">
        <div className="stack-sm">
          <BackTitle href={BACK} title={texts("Key")} />
          <p>{texts("Key.Note")}</p>
        </div>
        <RecoveryKeyCard recoveryKey={key} />
        <Check
          checked={kept}
          onChange={(checked) => {
            setKept(checked);
            setUnkept(false);
          }}
          error={unkept ? texts("Key.NotKept") : undefined}
        >
          {texts("Key.Kept")}
        </Check>
        <ActionBar>
          {wayOut}
          <Button look="primary" onClick={() => (kept ? go("check") : setUnkept(true))}>
            {texts("Continue")}
          </Button>
        </ActionBar>
      </div>
    );
  }

  const { unfinished } = signIn;
  const activate = () => (account.get().state === "signed-in" ? void showKey() : void signIn.start());
  const another = unfinished?.end === "refused";
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Offer")} />
        <p>{texts("Offer.Note")}</p>
      </div>
      {unfinished && <SignInProblem end={unfinished} refused="Refused.Note" />}
      {failed && (
        <Alert kind="error" role="alert" title={texts("NoSetUp")}>
          <p>{texts("NoSetUp.Note")}</p>
        </Alert>
      )}
      <ul className="facts">
        <Fact icon="i-copy" name={texts("Fact.Regular")}>
          {texts("Fact.Regular.Note")}
        </Fact>
        <Fact icon="i-lock" name={texts("Fact.Encrypted")}>
          {texts("Fact.Encrypted.Note")}
        </Fact>
        <Fact icon="i-profile" name={texts("Fact.Yours")}>
          {texts("Fact.Yours.Note")}
        </Fact>
      </ul>
      <Alert kind="warn" icon="i-lock" title={texts("Offer.Key")}>
        <p>{texts("Offer.Key.Note")}</p>
      </Alert>
      <p className="muted small">{texts("Offer.Later")}</p>
      <ActionBar>
        {wayOut}
        <Button look="primary" busy={busy || signIn.busy} onClick={another ? () => void signIn.start(true) : activate}>
          {texts(another ? "Another" : unfinished && unfinished.end !== "left" ? "Again" : "TurnOn")}
        </Button>
      </ActionBar>
    </div>
  );
}

const Fact = ({ icon, name, children }: { icon: IconName; name: string; children: ReactNode }) => (
  <li>
    <Icon name={icon} />
    <span>
      <strong>{name}</strong> {children}
    </span>
  </li>
);
