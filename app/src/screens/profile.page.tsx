import { useState } from "react";
import { account, signOut } from "../account/account";
import { AccountRefused, SignInAlert, accountTexts as texts } from "../account/SignInScreens";
import { useSignIn } from "../account/useSignIn";
import { Alert } from "../components/Alert";
import { Button } from "../components/Button";
import { Card } from "../components/Card";
import { SectionHead } from "../components/SectionHead";
import { focusTitle, useBack } from "../navigation";
import { page } from "../page";
import { useStore } from "../store";
import { common } from "../texts/texts";
import { ConnectedApps } from "./apps/ConnectedApps";
import { ChangelogLink } from "./changelog/ChangelogLink";
import { DeviceSection } from "./profile/DeviceSection";
import { Logbook } from "./profile/Logbook";
import { useNotice } from "./profile/notice";
import { ProfileSections } from "./profile/ProfileSections";
import { Reset } from "./profile/Reset";

function Profile() {
  const notice = useNotice("/profile");
  const signedIn = useStore(account);
  const [signOutEnd, setSignOutEnd] = useState<"done" | "failed" | null>(null);
  const { busy, unfinished, start, forget } = useSignIn(() => {});
  useBack(unfinished?.end === "refused", forget);
  if (unfinished?.end === "refused") {
    return <AccountRefused account={unfinished} busy={busy} onBack={forget} onAnother={() => void start(true)} />;
  }
  const leave = async () => {
    setSignOutEnd(
      await signOut().then(
        () => "done",
        () => "failed",
      ),
    );
    // What is said is at the top, and the button that was pressed has gone.
    scrollTo(0, 0);
    focusTitle();
  };
  const enter = () => {
    setSignOutEnd(null);
    void start();
  };
  return (
    <div className="stack-lg">
      <h1>{common("Nav.Profile")}</h1>
      {notice && (
        <Alert kind="success" role="status" {...(notice.title && { title: notice.title })}>
          {notice.title ? <p>{notice.text}</p> : notice.text}
        </Alert>
      )}
      {signOutEnd === "done" && signedIn.state === "signed-out" && (
        <Alert role="status" title={texts("SignedOut")}>
          <p>{texts("SignedOut.Note")}</p>
        </Alert>
      )}
      {signOutEnd === "failed" && signedIn.state === "signed-in" && (
        <Alert kind="error" role="alert" title={texts("NotSignedOut")}>
          <p>{texts("NotSignedOut.Note")}</p>
        </Alert>
      )}
      {unfinished && signedIn.state === "signed-out" && <SignInAlert end={unfinished.end} />}
      <Logbook />
      {signedIn.state !== "opening" && (
        <section className="stack-sm" aria-labelledby="connection">
          <SectionHead id="connection" title={texts("Connection")} />
          <Card gap="sm">
            {signedIn.state === "signed-in" ? (
              <>
                <p>{signedIn.name}</p>
                <Button block onClick={() => void leave()}>
                  {texts("SignOut")}
                </Button>
                <p className="muted small">{texts("SignOut.Note")}</p>
              </>
            ) : (
              <>
                <p>{texts("NotNeeded")}</p>
                <Button block busy={busy} onClick={enter}>
                  {texts("SignIn")}
                </Button>
              </>
            )}
          </Card>
        </section>
      )}
      <ProfileSections />
      <ConnectedApps />
      <DeviceSection />
      <ChangelogLink />
      <Reset />
    </div>
  );
}

export default page("/profile", Profile);
