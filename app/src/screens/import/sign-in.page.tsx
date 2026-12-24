import { openSite } from "../../account/account";
import { AccountRefused, SignInAlert, accountTexts as texts } from "../../account/SignInScreens";
import { useSignIn } from "../../account/useSignIn";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { BACK, back, open } from "../../navigation";
import { page } from "../../page";

/** Before the copy of the logbook of the site (carnet-du-site-ecrans.html, 2 to 2e), which is « /import ». */
function SignIn() {
  // The copy takes the place of this screen: back from it leads to the choice before.
  const { busy, unfinished, start } = useSignIn(() => {
    back();
    open("/import");
  });
  if (unfinished?.end === "refused") {
    return <AccountRefused account={unfinished} busy={busy} onBack={back} onAnother={() => void start(true)} />;
  }
  const again = unfinished?.end === "offline" || unfinished?.end === "unavailable";
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("Bring")} />
        {!unfinished && <p>{texts("Bring.Note")}</p>}
      </div>
      {unfinished && <SignInAlert end={unfinished.end} />}
      <ul className="card facts">
        <li>
          <Icon name="i-profile" />
          <span>
            <strong>{texts("Fact.Account")}</strong> {texts("Fact.Account.Note")}
          </span>
        </li>
        <li>
          <Icon name="i-copy" />
          <span>
            <strong>{texts("Fact.Copy")}</strong> {texts("Fact.Copy.Note")}
          </span>
        </li>
      </ul>
      <Alert title={texts("Waiting")}>
        <p>{texts("Waiting.Note")}</p>
        <div className="title-row">
          <Button small onClick={() => void openSite()}>
            {texts("OpenSite")}
          </Button>
        </div>
      </Alert>
      <p className="muted">{texts("NothingToDeclare")}</p>
      <ActionBar>
        <Button look="primary" busy={busy} onClick={() => void start()}>
          {texts(again ? "Again" : "SignIn")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/import/sign-in", SignIn);
