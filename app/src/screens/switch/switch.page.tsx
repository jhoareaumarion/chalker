import { useEffect, useState } from "react";
import { account, signIn } from "../../account/account";
import { backing } from "../../backup/automatically";
import { useData } from "../../data/useData";
import { beginNew, logbook, logbookBegun } from "../../logbook";
import { close, focusTitle, open, useBack } from "../../navigation";
import { page } from "../../page";
import type { Database } from "../../storage/database";
import { useStore } from "../../store";
import type { Site } from "../../switch/site";
import { appSwitch, where } from "../../switch/switch";
import type { Passage as Passed } from "../../switch/switching";
import { texts } from "../../switch/words";
import { TurnOn } from "../backup/TurnOn";
import { Failed, Running } from "../import/CopyScreens";
import { Done, Elsewhere, Empty, Passage } from "./After";
import { BackupStep } from "./BackupStep";
import { Intro, Waiting } from "./Before";
import { Confirm } from "./Confirm";
import { Choose, Copied, Differs, RunFirst } from "./Copy";

/** Read again when the logbook, the backups or the answer of the site move. */
const readPassage = (_: Database, _backups: string, _undone: string | null): Promise<Passed | null> =>
  appSwitch.passage(where.get()?.site ?? null);

function usePassage() {
  const { on, last } = useStore(backing);
  const undone = useStore(where)?.site.undone?.switchedAt ?? null;
  return useData(readPassage, JSON.stringify([on, last?.id, last?.mark]), undone);
}

/**
 * The passage from the site to the app (passer-a-l-appli-ecrans.html, 1 to 9 and 11). What is done is read in the
 * logbook, and what is under way in `appSwitch`: this page may be left, or the app closed, anywhere.
 */
function Switch() {
  const copy = useStore(appSwitch.copy);
  const asking = useStore(appSwitch.asking);
  const said = useStore(where);
  const inUse = useStore(logbook) === true;
  const who = useStore(account);
  const passage = usePassage();
  /** Before the copy. */
  const [begun, setBegun] = useState(false);
  /** The site has said that there is nothing to copy, or not any more. */
  const [told, setTold] = useState<Site["state"] | null>(null);
  /** Past the screen that says what is done. */
  const [going, setGoing] = useState(false);

  const first = passage?.row.first ?? !inUse;
  const start = () => void appSwitch.start({ first });
  /** « Plus tard »: on a first opening there is no logbook to go back to, only what is done. */
  const later = () => {
    appSwitch.leave();
    setGoing(false);
    setTold(null);
    if (inUse || !passage) close();
  };
  const leave = () => {
    appSwitch.leave();
    close();
  };
  const signInAgain = async (another: boolean) => {
    const { end } = await signIn({ another });
    if (end === "signed-in") start();
  };

  const elsewhere = asking === "elsewhere" || copy.at === "elsewhere" || told === "switched" || told === "deleted";
  const empty = copy.at === "empty" || told === "none";
  const view = elsewhere
    ? "elsewhere"
    : empty
      ? "empty"
      : copy.at !== "none"
        ? copy.at === "placing"
          ? "running"
          : copy.at
        : passage === undefined
          ? "opening"
          : passage === null
            ? begun
              ? "waiting"
              : "intro"
            : passage.next === "done"
              ? "done"
              : going
                ? passage.next === "ask"
                  ? "confirm"
                  : asking === "changed"
                    ? "confirm"
                    : passage.next
                : "passage";

  // biome-ignore lint/correctness/useExhaustiveDependencies: each view has its title.
  useEffect(() => {
    scrollTo(0, 0);
    focusTitle();
  }, [view]);

  // « Arrêter » is the way out of a copy, and nothing leaves one that is being put in place.
  // The last screens have a way back of their own.
  const ownBack = ["intro", "opening", "done", "elsewhere", "empty"].includes(view);
  useBack(!ownBack, () => {
    if (view === "running" || asking === "asking") return;
    if (view === "waiting") return setBegun(false);
    if (view === "passage") return leave();
    if (view === "copied") return appSwitch.leave();
    later();
  });

  if (view === "elsewhere" && said) {
    return (
      <Elsewhere
        site={said.site}
        onBack={leave}
        onRestore={() => {
          appSwitch.leave();
          open("/restore");
        }}
        onSite={async () => {
          appSwitch.leave();
          // The copy that is here already is the one of before the switch.
          if (!inUse && (await appSwitch.keepCopy())) return logbookBegun();
          open("/import");
        }}
        inUse={inUse}
        onNew={inUse || passage ? null : beginNew}
      />
    );
  }
  switch (view) {
    case "empty":
      return (
        <Empty
          name={who.state === "signed-in" ? who.name : ""}
          onBack={leave}
          onAnother={() => {
            setTold(null);
            appSwitch.leave();
            void signIn({ another: true }).then(({ end }) => {
              if (end === "signed-in") start();
            });
          }}
          onNew={inUse ? null : beginNew}
        />
      );
    case "intro":
      return (
        <Intro
          onLater={leave}
          onBegin={({ state }) => {
            if (state === "open") setBegun(true);
            else setTold(state);
          }}
        />
      );
    case "waiting":
      return <Waiting offline={false} onLater={later} onCopy={start} />;
    case "running":
      return <Running step={copy.at === "running" ? copy.step : { step: "place" }} onStop={() => appSwitch.leave()} />;
    case "run":
      return <RunFirst onLater={later} onAgain={start} />;
    case "choose":
      if (copy.at !== "choose") return null;
      return <Choose {...copy} onLater={later} onChoose={(kept) => void appSwitch.choose(kept)} />;
    case "difference":
      if (copy.at !== "difference") return null;
      return <Differs differences={copy.differences} onLater={later} onAgain={start} />;
    case "failed":
      if (copy.at !== "failed" || copy.problem === "noLogbook") return null;
      if (copy.problem === "network" && copy.done === 0) return <Waiting offline onLater={later} onCopy={start} />;
      return (
        <Failed
          failure={{ ...copy, problem: copy.problem }}
          onLater={later}
          onAgain={start}
          onSignIn={(another) => void signInAgain(another)}
        />
      );
    case "copied":
      if (!passage) return null;
      return (
        <Copied
          row={passage.row}
          onAgain={start}
          onContinue={() => {
            setGoing(true);
            appSwitch.leave();
          }}
        />
      );
    case "key":
      return <TurnOn without={texts("Later")} onWithout={later} onTurnedOn={() => {}} forSwitch />;
    case "backup":
      return <BackupStep onLater={later} />;
  }
  if (!passage) return null;
  if (view === "confirm") return <Confirm passage={passage} onLater={later} onCopyAgain={start} />;
  if (view === "done") return <Done row={passage.row} onLeave={() => appSwitch.leave()} />;
  return <Passage passage={passage} onContinue={() => setGoing(true)} />;
}

export default page("/switch", Switch, { alone: true });
