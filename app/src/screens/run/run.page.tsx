import { useEffect, useRef, useState, useSyncExternalStore } from "react";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { useData } from "../../data/useData";
import { BACK, back, focusTitle, openInPlace, useBack } from "../../navigation";
import { isOnScreen } from "../../onScreen";
import { page } from "../../page";
import { readState } from "../../reminders/reminders";
import { runMinutes, runScoredParts } from "../../rules/run-progress";
import { isRunOffered } from "../../run/offered";
import { OpenRun, type RunPress } from "../../run/openRun";
import { type NotificationState, notifications } from "../../run/phone";
import { common, componentTexts } from "../../texts/texts";
import { tellSaved } from "../entry/AfterSave";
import { NoScreen } from "../NoScreen";
import { RunDuration } from "./RunDuration";
import { RunFeeling } from "./RunFeeling";
import { RunNotifications } from "./RunNotifications";
import { RunRecap, type RunRefusal } from "./RunRecap";
import { RunScores } from "./RunScores";
import { RunStart } from "./RunStart";
import { RunStep } from "./RunStep";
import { type RunRead, readRun, readRunWorkout } from "./readRun";
import { texts } from "./words";

/** What the card before the session says of the nights. */
type NightCard = Pick<RunRead, "nights" | "wait" | "shortNights">;

/** Run.cshtml: a planned session done step by step, at the front of the phone (#1119). */
function Run({ id }: { id: string }) {
  const today = useToday();
  const read = useData(readRun, id, today);
  // It goes on with the plan it began with: the session is done as soon as it is saved, and midnight may pass.
  const [opened, setOpened] = useState<RunRead | null>(null);
  if (!opened && read && isRunOffered(read.source.session, today)) setOpened(read);
  // The nights of the day it was opened on are still read: see `Opened`.
  if (opened) return <Opened read={opened} latest={read ?? null} />;
  if (read === undefined) return null;
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Run.Title")} />
      <NoScreen icon="i-sessions" />
    </div>
  );
}

function Opened({ read: { source, history, isToday, ...first }, latest }: { read: RunRead; latest: RunRead | null }) {
  const [run] = useState(() => new OpenRun(source));
  const state = useSyncExternalStore(run.state.subscribe, run.state.get);
  const { progress } = state;
  const { screen, startedAt } = progress;
  const isBegun = startedAt !== null;
  // A night that arrives changes the card until the athlete takes or refuses an adjustment, or begins.
  const [card, setCard] = useState<NightCard>(first);
  const [chosen, setChosen] = useState(false);
  if (!chosen && state.adjustment !== null) setChosen(true);
  const moves = !chosen && state.adjustment === null && !isBegun;
  // Past midnight the session is no more of today, and the card stays as it was.
  if (moves && latest?.isToday && (card.nights !== latest.nights || card.wait !== latest.wait)) setCard(latest);
  const { nights, wait, shortNights } = card;
  useEffect(() => {
    run.start();
    return () => run.stop();
  }, [run]);

  const [allowance, setAllowance] = useState<NotificationState | null>(null);
  useEffect(() => {
    // They may be turned on or off in the settings of Android meanwhile.
    const read = () => {
      if (isOnScreen()) void notifications.state().then(setAllowance);
    };
    read();
    document.addEventListener("visibilitychange", read);
    return () => document.removeEventListener("visibilitychange", read);
  }, []);
  const isRefused = allowance?.allowed === false;
  useEffect(() => {
    if (!isRefused) return;
    // Turned on meanwhile: the run that goes on is shown.
    return () => run.show();
  }, [run, isRefused]);
  /** What was pressed to begin, while the notifications are explained; null otherwise. */
  const [waiting, setWaiting] = useState<RunPress | null>(null);

  /** « Ton ressenti »: « first » before « Ta séance », « again » from it; null once passed, or when not asked. */
  const [feels, setFeels] = useState<"first" | "again" | null>(() => (isToday && !isBegun ? "first" : null));
  const felt = () => {
    run.turn();
    setFeels(null);
  };
  useBack(feels === "again" && waiting === null, felt);

  // A step after another keeps the place and the focus: it is told by its card. Another screen or part starts at its top.
  const view = waiting ? "notifications" : feels ? "feeling" : screen === "step" ? `step ${progress.part}` : screen;
  const drawn = useRef(view);
  useEffect(() => {
    if (drawn.current === view) return;
    drawn.current = view;
    scrollTo(0, 0);
    focusTitle();
  }, [view]);

  const [asked, setAsked] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const [saving, setSaving] = useState(false);
  const [refusal, setRefusal] = useState<RunRefusal | null>(null);
  const [linked, setLinked] = useState(true);
  const recorded = useData(readRunWorkout, source.session.id, screen === "end" ? startedAt : null) ?? null;
  const workout = recorded?.found ?? null;

  const press = (pressed: RunPress) => {
    setRefusal(null);
    const begins = !isBegun && (pressed === "begin" || (typeof pressed === "object" && "open" in pressed));
    if (begins && !waiting && allowance?.toAsk) {
      setWaiting(pressed);
      return;
    }
    run.press(pressed);
  };
  /** Both answers lead to the session. */
  const begin = () => {
    if (waiting) run.press(waiting);
    setWaiting(null);
  };
  const askAndroid = async () => {
    setAllowance(await notifications.ask());
    void readState().catch(() => {});
  };
  const ask = async () => {
    await askAndroid();
    begin();
  };
  useBack(waiting !== null, () => setWaiting(null));
  const quit = () => (isBegun ? setAsked(true) : back());
  useBack(!leaving && isBegun, () => {
    if (saving) return;
    if (screen === "duration") press("summary");
    else if (screen === "end") press(runScoredParts(state.plan, progress).length > 0 ? "score" : "home");
    else if (screen === "score") press("home");
    else setAsked(true);
  });
  // Once nothing takes back any more, it leaves.
  useEffect(() => {
    if (leaving) back();
  }, [leaving]);
  const leave = async () => {
    setRefusal(null);
    try {
      await run.leave();
      setAsked(false);
      setLeaving(true);
    } catch {
      setRefusal("failed");
    }
  };

  const save = async () => {
    // The button is where « Continuer » and « Série terminée » were.
    if (run.isBouncing()) return;
    setSaving(true);
    setRefusal(null);
    try {
      const saved = await run.save(linked ? workout : null);
      if (saved.problem !== null) return refuse(saved.problem);
      tellSaved(saved.session, saved.added);
      openInPlace((address) => address.startsWith(`/sessions/${source.session.id}`), `/sessions/${source.session.id}`);
    } catch {
      // Nothing was written: the run is still there, and so is what the phone keeps of it.
      refuse("failed");
    } finally {
      setSaving(false);
    }
  };
  const refuse = (problem: RunRefusal) => {
    setRefusal(problem);
    scrollTo(0, 0);
  };

  const screens = { run, state, press, onQuit: quit };
  return (
    <div id="run">
      {waiting !== null && (
        <RunNotifications
          onAsk={() => void ask()}
          onWithout={() => {
            notifications.goWithout();
            if (allowance) setAllowance({ ...allowance, toAsk: false });
            begin();
          }}
          onQuit={() => setWaiting(null)}
        />
      )}
      {screen === "start" && waiting === null && feels !== null && (
        <RunFeeling
          feeling={state.feeling}
          onAnswer={(answers) => run.feel(answers)}
          onDone={felt}
          onBack={feels === "first" ? quit : felt}
          backName={feels === "first" ? undefined : componentTexts("Back")}
        />
      )}
      {screen === "start" && waiting === null && feels === null && (
        <RunStart
          {...screens}
          nights={nights}
          wait={wait}
          history={history}
          shortNights={shortNights}
          onNotify={isRefused ? () => void askAndroid() : null}
          onFeel={isToday && !isBegun ? () => setFeels("again") : null}
        />
      )}
      {screen === "step" && <RunStep {...screens} />}
      {screen === "score" && <RunScores {...screens} />}
      {screen === "end" && (
        <RunRecap
          {...screens}
          watch={recorded?.watch ?? null}
          workout={workout}
          linked={linked}
          onLinked={setLinked}
          refusal={refusal}
          saving={saving}
          onSave={() => void save()}
        />
      )}
      {screen === "duration" && (
        <RunDuration
          minutes={progress.durationMinutes ?? runMinutes(progress, Date.now())}
          onSave={(minutes) => press({ minutes })}
        />
      )}
      <ConfirmDialog
        open={asked}
        onClose={() => {
          setAsked(false);
          setRefusal(null);
        }}
        title={texts("Run.Leave.Title")}
        stay={texts("Run.Leave.Stay")}
        confirm={{ text: texts("Run.Leave.Confirm"), look: "danger-solid", onClick: () => void leave() }}
      >
        <p>{texts("Run.Leave.Text")}</p>
        {refusal === "failed" && (
          <Alert kind="error" role="alert" title={common("Page.Failed")}>
            <p>{common("Page.Failed.Note")}</p>
          </Alert>
        )}
      </ConfirmDialog>
    </div>
  );
}

export default page("/sessions/:id/run", Run, { alone: true });
