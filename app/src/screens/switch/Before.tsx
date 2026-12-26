import { useState } from "react";
import { account, HomelabError, openSite } from "../../account/account";
import { AccountRefused, SignInAlert } from "../../account/SignInScreens";
import { useSignIn } from "../../account/useSignIn";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { focusTitle } from "../../navigation";
import { useStore } from "../../store";
import type { Site } from "../../switch/site";
import { where } from "../../switch/switch";
import { texts } from "../../switch/words";
import { Actions, Fact, Titled } from "./parts";

export interface IntroProps {
  onLater: () => void;
  /** Signed in, and the site has said where the logbook is. */
  onBegin: (site: Site) => void;
}

/** What the switch does, then the sign-in (1 and 1c of passer-a-l-appli-ecrans.html). */
export function Intro({ onLater, onBegin }: IntroProps) {
  const garmin = useStore(where)?.site.connectedApps.includes("garmin") ?? false;
  const [asking, setAsking] = useState(false);
  const [problem, setProblem] = useState<"offline" | "unavailable" | null>(null);
  const signIn = useSignIn(() => void ask());
  const { unfinished } = signIn;

  const fails = (why: "offline" | "unavailable") => {
    setProblem(why);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  const ask = async () => {
    setProblem(null);
    setAsking(true);
    try {
      const told = garmin;
      const site = await where.ask();
      if (site === null) return fails("unavailable");
      // Known only now: it is read before going on.
      if (!told && site.state === "open" && site.connectedApps.includes("garmin")) {
        scrollTo(0, 0);
        return requestAnimationFrame(focusTitle);
      }
      onBegin(site);
    } catch (error) {
      if (error instanceof HomelabError && error.problem === "signed-out") return void signIn.start();
      fails(error instanceof HomelabError && error.problem === "offline" ? "offline" : "unavailable");
    } finally {
      setAsking(false);
    }
  };

  if (unfinished?.end === "refused") {
    return (
      <AccountRefused
        account={unfinished}
        busy={signIn.busy}
        onBack={onLater}
        onAnother={() => void signIn.start(true)}
      />
    );
  }
  const end = problem ?? unfinished?.end;
  return (
    <Titled title={texts("Title")} note={texts("Note")}>
      {end && <SignInAlert end={end} />}
      {garmin && (
        <Alert title={texts("Garmin")}>
          <p>{texts("Garmin.Note")}</p>
        </Alert>
      )}
      <ul className="card facts">
        <Fact icon="i-copy" name={texts("Fact.Logbook")}>
          {texts("Fact.Logbook.Note")}
        </Fact>
        <Fact icon="i-lock" name={texts("Fact.Backup")}>
          {texts("Fact.Backup.Note")}
        </Fact>
        <Fact icon="i-sessions" name={texts("Fact.Site")}>
          {texts("Fact.Site.Note")}
        </Fact>
      </ul>
      <p className="muted">{texts("Needs")}</p>
      <Actions onLater={onLater}>
        <Button
          look="primary"
          busy={asking || signIn.busy}
          onClick={() => void (account.get().state === "signed-in" ? ask() : signIn.start())}
        >
          {texts(end && end !== "left" ? "Again" : "Begin")}
        </Button>
      </Actions>
    </Titled>
  );
}

/** What was noted without a network may still wait on the site (2 and 3a). */
export function Waiting({ offline, onLater, onCopy }: { offline: boolean; onLater: () => void; onCopy: () => void }) {
  return (
    <Titled title={texts("Waiting")} {...(!offline && { note: texts("Waiting.Note") })}>
      {offline && (
        <Alert kind="error" icon="i-offline" role="alert" title={texts("Offline")}>
          <p>{texts("Offline.Copy")}</p>
        </Alert>
      )}
      <ul className="card facts">
        <Fact icon="i-up" name={texts("Waiting.Open")}>
          {texts("Waiting.Open.Note")}
        </Fact>
        <Fact icon="i-check" name={texts("Waiting.Back")}>
          {texts("Waiting.Back.Note")}
        </Fact>
      </ul>
      <Button block onClick={() => void openSite("outbox")}>
        {texts("Outbox")}
      </Button>
      <Actions onLater={onLater}>
        <Button look="primary" onClick={onCopy}>
          {texts(offline ? "Again" : "Copy")}
        </Button>
      </Actions>
    </Titled>
  );
}
