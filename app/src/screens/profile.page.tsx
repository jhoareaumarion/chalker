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
import { useNotice } from "./profile/notice";
import { ProfileSections } from "./profile/ProfileSections";

function Profile() {
  const signedIn = useStore(account);
  const [signedOut, setSignedOut] = useState(false);
  const { busy, unfinished, start, forget } = useSignIn(() => {});
  useBack(unfinished?.end === "refused", forget);
  const notice = useNotice("/profile");
  if (unfinished?.end === "refused") {
    return <AccountRefused account={unfinished} busy={busy} onBack={forget} onAnother={() => void start(true)} />;
  }
  const leave = async () => {
    await signOut();
    setSignedOut(true);
    // The button that was pressed has gone.
    scrollTo(0, 0);
    focusTitle();
  };
  const enter = () => {
    setSignedOut(false);
    void start();
  };
  return (
    <div className="stack-lg">
      <h1>{common("Nav.Profile")}</h1>
      {notice && (
        <Alert kind="success" role="status">
          {notice}
        </Alert>
      )}
      {signedOut && signedIn.state === "signed-out" && (
        <Alert role="status" title={texts("SignedOut")}>
          <p>{texts("SignedOut.Note")}</p>
        </Alert>
      )}
      {unfinished && signedIn.state === "signed-out" && <SignInAlert end={unfinished.end} />}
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
    </div>
  );
}

export default page("/profile", Profile);
