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
import { Icon, type IconName } from "../../components/Icon";
import { BACK, focusTitle, useBack } from "../../navigation";
import { canBackUp } from "../../switch/switch";
import { texts as switchTexts } from "../../switch/words";
import { CheckKey } from "./CheckKey";
import { KeyToKeep } from "./KeyToKeep";
import { SignInProblem } from "./SignInProblem";

export interface TurnOnProps {
  /** The way out: « Continuer sans sauvegarde », or « Annuler » from Profil. */
  without: string;
  onWithout: () => void;
  /** Before the first backup starts: what it is to hold must be there. */
  prepare?: () => Promise<void>;
  onTurnedOn: () => void;
  /** The offer as a step of the switch, which needs a backup (5 of passer-a-l-appli-ecrans.html). */
  forSwitch?: boolean;
}

/** From the offer to the key that was checked (1 and 2 of sauvegarde-ecrans.html). Nothing is sent before its end. */
export function TurnOn({ without, onWithout, prepare, onTurnedOn, forSwitch = false }: TurnOnProps) {
  const [step, setStep] = useState<"offer" | "key" | "check">("offer");
  const [key, setKey] = useState<RecoveryKey | null>(null);
  const [kept, setKept] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState<"key" | "site" | null>(null);
  const signIn = useSignIn(() => void showKey());

  const go = (next: typeof step) => {
    setStep(next);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  const showKey = async () => {
    setBusy(true);
    setFailed(null);
    try {
      if (!forSwitch && !(await canBackUp())) {
        setBusy(false);
        return setFailed("site");
      }
      const { key } = await phone.setUpKey({ candidate: newRecoveryKey(), title: texts("Unlock") });
      setKey(key as RecoveryKey);
      go("key");
    } catch (error) {
      // Left in the window of Android, which has said why it was there.
      if ((error as { code?: string }).code !== "locked") setFailed("key");
    }
    setBusy(false);
  };
  const toTheOffer = () => {
    setKey(null);
    setKept(false);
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
      setFailed("key");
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
    return <KeyToKeep recoveryKey={key} kept={kept} onKept={setKept} wayOut={wayOut} onContinue={() => go("check")} />;
  }

  const { unfinished } = signIn;
  const activate = () => (account.get().state === "signed-in" ? void showKey() : void signIn.start());
  const another = unfinished?.end === "refused";
  const said = forSwitch
    ? { title: switchTexts("Key"), note: switchTexts("Key.Note"), go: switchTexts("Key.See") }
    : { title: texts("Offer"), note: texts("Offer.Note"), go: texts("TurnOn") };
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={said.title} />
        <p>{said.note}</p>
      </div>
      {unfinished && <SignInProblem end={unfinished} refused="Refused.Note" />}
      {failed && (
        <Alert kind="error" role="alert" title={failed === "site" ? switchTexts("Unavailable") : texts("NoSetUp")}>
          <p>{failed === "site" ? switchTexts("Unavailable.Note") : texts("NoSetUp.Note")}</p>
        </Alert>
      )}
      {!forSwitch && (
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
      )}
      <Alert kind="warn" icon="i-lock" title={texts("Offer.Key")}>
        <p>{texts("Offer.Key.Note")}</p>
      </Alert>
      {!forSwitch && <p className="muted small">{texts("Offer.Later")}</p>}
      <ActionBar>
        {wayOut}
        <Button look="primary" busy={busy || signIn.busy} onClick={another ? () => void signIn.start(true) : activate}>
          {another ? texts("Another") : unfinished && unfinished.end !== "left" ? texts("Again") : said.go}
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
