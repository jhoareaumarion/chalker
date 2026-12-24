import { type ReactNode, useEffect, useState } from "react";
import { account, signIn } from "../../account/account";
import { backing } from "../../backup/automatically";
import { texts as backupTexts } from "../../backup/words";
import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Count } from "../../components/Count";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { ProgressBar } from "../../components/ProgressBar";
import { Row } from "../../components/Row";
import { Tag } from "../../components/Tag";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { logbook, logbookBegun, START } from "../../logbook";
import { close, focusTitle, open, restart, useBack } from "../../navigation";
import { isOnScreen } from "../../onScreen";
import { page } from "../../page";
import type { Entries } from "../../site-copy/check";
import { type CopyState, megabytes } from "../../site-copy/copying";
import { siteCopy } from "../../site-copy/site-copy";
import {
  differenceLines,
  differencePoints,
  differenceText,
  differenceTitle,
  failureText,
  figureLines,
  sessionLine,
  texts,
} from "../../site-copy/words";
import type { Database } from "../../storage/database";
import { type SiteCopy, sessions } from "../../storage/tables";
import { useStore } from "../../store";
import { partTexts, skillsetName } from "../../texts/texts";
import { update } from "../../update/update";
import { TurnOn } from "../backup/TurnOn";
import { Facts } from "./Facts";
import { ReplaceDialog } from "./ReplaceDialog";

/** The copy from the site, once signed in (3 to 5b of carnet-du-site-ecrans.html). */
function Import() {
  const state = useStore(siteCopy);
  const former = useStore(siteCopy.former);
  const [question, setQuestion] = useState<Entries | null>(null);
  /** What follows the copy. */
  const [after, setAfter] = useState<"backups" | "ready" | null>(null);

  useEffect(() => {
    if (siteCopy.get().at !== "none") return;
    // Asked already from Profil; but no way here may erase an entry without a word.
    siteCopy.toAsk().then(
      (entries) => (entries ? setQuestion(entries) : void siteCopy.start()),
      () => void siteCopy.start(), // it says what is wrong with the data
    );
  }, []);

  // One that was there before: its page tells the rest (6d, 6e).
  const toItsPage = former !== null && (state.at === "copied" || state.at === "failed");
  useEffect(() => {
    if (toItsPage) logbookBegun("/profile", "/profile/site-copy");
  }, [toItsPage]);

  const view = after ?? (state.at === "running" ? "running" : state.at);
  // biome-ignore lint/correctness/useExhaustiveDependencies: each view has its title.
  useEffect(focusTitle, [view]);

  const leaves = state.at === "failed" || state.at === "empty";
  useBack(!question && state.at !== "none", () => {
    if (after === "backups") setAfter(null);
    else if (leaves) toTheStart();
  });

  if (toItsPage) return null;
  if (after === "ready") return <Ready />;
  if (after === "backups") {
    const ready = () => setAfter("ready");
    return <TurnOn without={backupTexts("Without")} onWithout={ready} onTurnedOn={ready} />;
  }
  switch (state.at) {
    case "none":
      return (
        <div className="stack">
          <h1>{texts("Copying")}</h1>
          <ReplaceDialog
            open={question !== null}
            entries={question}
            copiedAt={null}
            onClose={() => {
              setQuestion(null);
              close();
            }}
            onConfirm={() => {
              setQuestion(null);
              void siteCopy.start();
            }}
          />
        </div>
      );
    case "running":
      return <Running step={state.step} />;
    case "failed":
      return <Failed failure={state} />;
    case "empty":
      return <Empty />;
    case "difference":
      return <Differs copy={state.copy} placing={state.placing} />;
    case "copied":
      return <Copied copy={state.copy} onContinue={() => setAfter(backing.get().on ? "ready" : "backups")} />;
  }
}

/** Where the athlete came from: the first screen, or their logbook. */
function toTheStart() {
  siteCopy.leave();
  if (!logbook.get()) restart(START);
  else if (siteCopy.former.get()) logbookBegun("/profile", "/profile/site-copy");
  else logbookBegun("/profile");
}

const Screen = ({ title, children }: { title: string; children: ReactNode }) => (
  <div className="stack">
    <h1>{title}</h1>
    {children}
  </div>
);

function Running({ step }: Pick<Extract<CopyState, { at: "running" }>, "step">) {
  useScreenOn();
  return (
    <div className="stack">
      <div className="stack-sm">
        <h1>{texts("Copying")}</h1>
        <p>{texts("Copying.Note")}</p>
      </div>
      {step.step === "download" ? <Download {...step} /> : <Checking />}
      <p className="muted">{texts("Copying.Unchanged")}</p>
      <ActionBar>
        <Button look="ghost" disabled={step.step === "place"} onClick={toTheStart}>
          {texts("Stop")}
        </Button>
      </ActionBar>
    </div>
  );
}

/** The phone does not go to sleep in the middle: Android would soon cut the network. */
function useScreenOn() {
  useEffect(() => {
    let copying = true;
    let held: WakeLockSentinel | undefined;
    const hold = async () => {
      if (!isOnScreen()) return;
      // Refused with a low battery, and absent from an old WebView: the athlete keeps the screen on.
      const lock = await navigator.wakeLock?.request("screen").catch(() => undefined);
      if (!copying) return void lock?.release();
      held = lock;
    };
    void hold();
    // Android takes it back when the athlete leaves the app.
    document.addEventListener("visibilitychange", hold);
    return () => {
      copying = false;
      document.removeEventListener("visibilitychange", hold);
      void held?.release();
    };
  }, []);
}

function Download(step: { done: number; total: number }) {
  const { done, total } = megabytes(step);
  const [received, all] = [String(done), String(total)];
  return (
    <>
      <Card gap="sm">
        <div className="title-row">
          <p>
            <strong>{texts("Download")}</strong>
          </p>
          <Count>{texts("Download.Count", received, all)}</Count>
        </div>
        <ProgressBar value={step.done} max={Math.max(1, step.total)} name={texts("Download.Name", received, all)} />
      </Card>
      <p className="muted">{texts("Download.Next")}</p>
    </>
  );
}

function Checking() {
  return (
    <List>
      <Row title={texts("Download")} note={texts("Download.Done")} end={<Icon name="i-check" />} />
      <Row busy title={texts("Check")} note={texts("Check.Now")} />
    </List>
  );
}

function Failed({ failure }: { failure: Extract<CopyState, { at: "failed" }> }) {
  const { title, note } = failureText(failure);
  const { problem } = failure;
  const [text, does] =
    problem === "version"
      ? ([texts("Update"), () => void update.start()] as const)
      : problem === "signedOut"
        ? ([texts("SignIn"), () => void signInAgain()] as const)
        : problem === "refused"
          ? ([texts("OtherAccount"), () => void signInAgain(true)] as const)
          : ([texts("Again"), () => void siteCopy.start()] as const);
  return (
    <Screen title={texts("Failed")}>
      <Alert kind="error" role="alert" title={title} {...(problem === "network" && { icon: "i-offline" })}>
        <p>{[note, texts("Failed.Nothing")].filter(Boolean).join(" ")}</p>
      </Alert>
      <p className="muted">{texts("Failed.Again")}</p>
      <ActionBar>
        <Button look="ghost" onClick={toTheStart}>
          {texts("Later")}
        </Button>
        <Button look="primary" onClick={does}>
          {text}
        </Button>
      </ActionBar>
    </Screen>
  );
}

/** The sign-in, then the copy. Its own page tells what goes wrong with it. */
async function signInAgain(another = false) {
  const { end } = await signIn({ another });
  if (end === "signed-in") return siteCopy.start();
  if (end === "left") return;
  toTheStart();
  open("/import/sign-in");
}

function Empty() {
  const who = useStore(account);
  return (
    <Screen title={texts("Empty")}>
      <p>{texts("Empty.Note", who.state === "signed-in" ? who.name : "")}</p>
      <p>{texts("Empty.Other")}</p>
      <ActionBar>
        <Button look="ghost" onClick={toTheStart}>
          {texts("Back")}
        </Button>
        <Button look="primary" onClick={() => void signInAgain(true)}>
          {texts("OtherAccount")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

function Differs({ copy: { differences }, placing }: { copy: SiteCopy; placing: boolean }) {
  return (
    <Screen title={differenceTitle(differences)}>
      <Alert kind="warn" title={differencePoints(differences)}>
        <p>{differenceText(differences)}</p>
      </Alert>
      {differences.map((difference) => (
        <Card gap="sm" key={difference.area}>
          <div className="title-row">
            <p className="label">{texts(`Area.${difference.area}`)}</p>
            <Tag look="error">{texts("Difference")}</Tag>
          </div>
          <Facts items={differenceLines(difference)} />
        </Card>
      ))}
      <p>{texts("Site.Whole")}</p>
      <ActionBar>
        <Button look="ghost" busy={placing} onClick={() => void siteCopy.keep()}>
          {texts("Keep")}
        </Button>
        <Button look="primary" disabled={placing} onClick={() => void siteCopy.start()}>
          {texts("CopyAgain")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

/** One that was kept with a difference has said so already: what was found is all there is to show. */
function Copied({ copy, onContinue }: { copy: SiteCopy; onContinue: () => void }) {
  const last = useData(readLastSession);
  return (
    <Screen title={texts("Copied")}>
      {copy.differences.length === 0 && (
        <Alert kind="success" role="status" title={texts("Copied.Same")}>
          <p>{texts("Copied.Same.Note")}</p>
        </Alert>
      )}
      <Card gap="sm">
        <Facts
          items={figureLines(copy.figures, [
            "sessions",
            "records",
            "prs",
            "skills",
            "totalKg",
            "addedMovements",
            "watch",
          ])}
        />
      </Card>
      {last && (
        <Card gap="sm">
          <p className="label">{texts("Last")}</p>
          <p>{last}</p>
          <p className="muted small">{texts("Last.Note")}</p>
        </Card>
      )}
      <ActionBar>
        <Button look="primary" onClick={onContinue}>
          {texts("Continue")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

/** « Sam. 19 déc. 2026 · Back squat, AMRAP 12′ »: the last one that was done, null without one. */
async function readLastSession(data: Database): Promise<string | null> {
  const latest =
    "id = (select id from sessions where is_planned = 0 order by performed_on desc, performed_at desc, created_at desc limit 1)";
  const [last] = await data.all(sessions, latest);
  const self = { ...catalogues, text: partTexts, skillsetName, warmupEnabled: true };
  return last ? sessionLine(last, await allMovements(data), self) : null;
}

function Ready() {
  const { on } = useStore(backing);
  /** The app from its first page, or from a session to note. */
  const go = (...pages: string[]) => {
    siteCopy.leave();
    logbookBegun(...pages);
  };
  return (
    <Screen title={texts("Ready")}>
      <List flat>
        <Row title={texts("Ready.Skills")} note={texts("Ready.Taken")} />
        <Row title={texts("Ready.Maxes")} note={texts("Ready.Taken")} />
        <Row title={backupTexts("Backups")} note={backupTexts(on ? "Ready.On" : "Ready.Off")} />
      </List>
      <ActionBar>
        <Button look="ghost" onClick={() => go()}>
          {texts("Home")}
        </Button>
        <Button look="primary" icon="i-plus" onClick={() => go("/sessions/choose")}>
          {texts("NewSession")}
        </Button>
      </ActionBar>
    </Screen>
  );
}

export default page("/import", Import, { alone: true });
