import { type ReactNode, useEffect, useRef, useState } from "react";
import { account } from "../../account/account";
import { AccountRefused, accountTexts } from "../../account/SignInScreens";
import { useSignIn } from "../../account/useSignIn";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { BulletList } from "../../components/BulletList";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Icon, type IconName } from "../../components/Icon";
import { type Brand, type ConnectEnd, interrupted } from "../../connections/connections";
import { BACK, focusTitle, openInPlace, useBack } from "../../navigation";
import { page } from "../../page";
import { readings } from "../../readings/automatically";
import { useStore } from "../../store";
import { NotFound } from "../profile/NotFound";
import { PrivacyLink } from "../profile/Privacy";
import { brandOf, useConnectedApps } from "./apps";
import { brandText, brandWords, texts } from "./words";

/** What is said above the screen once a try has ended: each way back that connects nothing lands here (3 to 3c, 9). */
function Said({ brand, end }: { brand: Brand; end: SaidEnd }) {
  const { name } = brandWords[brand];
  switch (end) {
    case "offline":
      return (
        <Alert kind="error" icon="i-offline" role="alert" title={texts("End.offline")}>
          <p>{texts("End.offline.Note", name)}</p>
        </Alert>
      );
    case "denied":
      return (
        <Alert kind="error" icon="i-x" role="alert" title={texts("End.denied", name)}>
          <p>{texts("End.denied.Note")}</p>
        </Alert>
      );
    case "left":
      return (
        <Alert role="status" title={texts("End.left")}>
          <p>{texts("End.left.Note", name)}</p>
        </Alert>
      );
    case "sign-in-left":
      return (
        <Alert role="status" title={accountTexts("Left")}>
          <p>{accountTexts("Left.Note")}</p>
        </Alert>
      );
    case "unavailable":
      return (
        <Alert kind="error" role="alert" title={texts("End.unavailable", name)}>
          <p>{texts("End.unavailable.Note")}</p>
        </Alert>
      );
    case "signed-out":
      return (
        <Alert icon="i-profile" title={texts("SignedOut")}>
          <p>{texts("SignedOut.Note")}</p>
        </Alert>
      );
    case "signed-in":
      return (
        <Alert kind="success" role="status" title={texts("SignedIn")}>
          <p>{texts("SignedIn.Note", name)}</p>
        </Alert>
      );
  }
}
type SaidEnd = "offline" | "denied" | "left" | "sign-in-left" | "unavailable" | "signed-out" | "signed-in";

const Fact = ({ icon, title, children }: { icon: IconName; title: string; children: ReactNode }) => (
  <li>
    <Icon name={icon} />
    <span>
      <strong>{title}</strong> {children}
    </span>
  </li>
);

/** Before leaving for the page of a brand, the same screen for all of them (2 to 3c, 5d, 9 of connecter-appli-ecrans.html). */
function Connecting({ brand }: { brand: Brand }) {
  const { name } = brandWords[brand];
  const apps = useConnectedApps();
  const signedIn = useStore(account);
  const stopped = useStore(interrupted);
  const [ended, setEnded] = useState<ConnectEnd["end"] | "signed-in" | null>(null);
  const [busy, setBusy] = useState(false);
  /** Kept from before: an account that is refused is no longer signed in. */
  const refusedName = useRef("");
  const signIn = useSignIn(() => {
    setEnded("signed-in");
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  });
  // A former end is over once the page is left.
  useEffect(
    () => () => {
      if (interrupted.get()?.brand === brand) interrupted.set(null);
    },
    [brand],
  );
  const refusedBySignIn = signIn.unfinished?.end === "refused" ? signIn.unfinished : null;
  const end = ended ?? (stopped?.brand === brand ? stopped.end : null);
  const refused =
    refusedBySignIn ??
    (end === "not-member" || end === "unknown-athlete"
      ? { end: "refused" as const, name: signedIn.state === "signed-in" ? signedIn.name : refusedName.current }
      : null);
  const forget = () => {
    signIn.forget();
    interrupted.set(null);
    setEnded(null);
    requestAnimationFrame(focusTitle);
  };
  useBack(refused !== null, forget);
  useBack(busy, () => {}); // the page of the brand is over the app, or its answer is on its way

  const go = async () => {
    if (signedIn.state === "signed-in") refusedName.current = signedIn.name;
    signIn.forget();
    setEnded(null);
    setBusy(true);
    requestAnimationFrame(focusTitle);
    const { end } = await readings.connect(brand);
    setBusy(false);
    if (end === "connected") {
      return openInPlace((address) => address.startsWith("/profile/apps"), `/profile/apps/${brand}`);
    }
    setEnded(end);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };

  if (busy) {
    return (
      <div className="stack">
        <div className="stack-sm">
          <h1>{texts("Connecting", name)}</h1>
          <p role="status">{texts("Connecting.Note")}</p>
        </div>
      </div>
    );
  }
  if (refused) {
    return (
      <AccountRefused account={refused} busy={signIn.busy} onBack={forget} onAnother={() => void signIn.start(true)} />
    );
  }

  const again = apps?.some((app) => app.brand === brand && app.readAt !== null) ?? false;
  const signedOut = signedIn.state === "signed-out";
  const left = signIn.unfinished?.end;
  const said: SaidEnd | null =
    left && left !== "refused"
      ? left === "left"
        ? "sign-in-left"
        : left
      : end && end !== "connected" && end !== "signed-out" && end !== "not-member" && end !== "unknown-athlete"
        ? end
        : null;
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts(again ? "Reconnect.Name" : "Connect.Title", name)} />
      {said ? <Said brand={brand} end={said} /> : signedOut && <Said brand={brand} end="signed-out" />}
      <Card gap="sm">
        <p>{texts("Receives", name)}</p>
        <BulletList>
          <li>{brandText(brand, "Receives.1")}</li>
          <li>{brandText(brand, "Receives.2")}</li>
        </BulletList>
      </Card>
      <ul className="card facts">
        <Fact icon="i-lock" title={texts("Fact.Here")}>
          {texts("Fact.Here.Note", name)}
        </Fact>
        <Fact icon="i-check" title={texts("Fact.Consent")}>
          {texts("Fact.Consent.Note", name)}
        </Fact>
        <Fact icon="i-down" title={texts("Fact.Start")}>
          {again ? texts("Fact.Start.Again") : brandText(brand, "First")}
        </Fact>
        <Fact icon="i-info" title={texts("Fact.Then")}>
          {brandText(brand, "Then")}
        </Fact>
      </ul>
      <PrivacyLink />
      <ActionBar>
        {signedOut ? (
          <Button look="primary" busy={signIn.busy} onClick={() => void signIn.start()}>
            {texts("SignIn")}
          </Button>
        ) : (
          <Button look="primary" onClick={() => void go()}>
            {texts("Continue", name)}
          </Button>
        )}
      </ActionBar>
    </div>
  );
}

function Connect({ brand: word }: { brand: string }) {
  const brand = brandOf(word);
  return brand ? <Connecting brand={brand} /> : <NotFound />;
}

export default page("/profile/apps/:brand/connect", Connect, { alone: true });
