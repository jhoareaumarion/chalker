import { useEffect, useRef, useState } from "react";
import { backing } from "../../backup/automatically";
import { texts as backupTexts } from "../../backup/words";
import { useToday } from "../../clock";
import { type Begun, beginLogbook, declaredSkills, maxError, START_LIFTS } from "../../data/start";
import { erased, logbookBegun, START } from "../../logbook";
import { focusTitle, useBack } from "../../navigation";
import { page } from "../../page";
import { database } from "../../storage/storage";
import { useStore } from "../../store";
import { readSwitch } from "../../switch/switching";
import { TurnOn } from "../backup/TurnOn";
import { useAction } from "../prs/useAction";
import { Choice } from "./Choice";
import { type Arrival, forgetArrival, keepArrival, readArrival } from "./draft";
import { GiveUpCopy } from "./GiveUpCopy";
import { Level } from "./Level";
import { Maxes } from "./Maxes";
import { Ready } from "./Ready";
import { Skills } from "./Skills";
import "./start.css";
import { Tiles } from "./Tiles";
import { counted, startTexts as texts } from "./words";

/**
 * The first arrival (arrivee.html): the tiles, then the starting level. It is kept at each step, so that the app closed
 * in the middle comes back where it was; the database is written once, at the end.
 */
function Start() {
  const today = useToday();
  const [arrival, setArrival] = useState(readArrival);
  const [begun, setBegun] = useState<Begun | null>(null);
  const [missed, setMissed] = useState(0);
  const [refused, setRefused] = useState(0);
  const { busy, run } = useAction();
  const [givingUp, setGivingUp] = useState(false);
  const backups = useStore(backing).on;
  /** The logbook, once written: a second try of what follows must not begin another one. */
  const written = useRef<Begun | null>(null);
  const afterErasing = useStore(erased);
  const { screen, tile, sex, skills, maxes } = arrival;

  const keep = (changed: Partial<Arrival>) =>
    setArrival((former) => {
      const next = { ...former, ...changed };
      keepArrival(next);
      return next;
    });

  const shown = begun ? "ready" : screen;
  // biome-ignore lint/correctness/useExhaustiveDependencies: each screen has its title.
  useEffect(() => {
    scrollTo(0, 0);
    focusTitle();
  }, [shown]);

  const invalid = () => START_LIFTS.some((lift) => maxError(maxes[lift] ?? "", today) !== null);
  const toLevel = () => keep({ screen: "level" });
  /** What was copied for a switch that is not over goes first, once the athlete knows. */
  const begin = async () => ((await readSwitch(await database()))?.first ? setGivingUp(true) : toLevel());
  const leaveMaxes = () => {
    if (invalid()) return setRefused((times) => times + 1);
    setRefused(0);
    toLevel();
  };

  const finish = () => {
    if (!sex) return setMissed((times) => times + 1);
    if (invalid()) {
      setRefused((times) => times + 1);
      return keep({ screen: "maxes" });
    }
    keep({ screen: "backups" });
  };

  /** The first backup holds it: it is there before they are on. */
  const write = async () => {
    if (!sex) throw new Error("The sex is asked first");
    written.current ??= await beginLogbook(await database(), { sex, skills, maxes }, today, new Date().toISOString());
    forgetArrival();
  };
  const ready = () => setBegun(written.current);

  // The tiles take back themselves (Tiles.tsx).
  useBack(!!begun || screen !== "tiles", () => {
    if (begun) logbookBegun();
    else if (written.current) ready();
    else if (screen === "choice") keep({ screen: "tiles" });
    else if (screen === "level") keep({ screen: "choice" });
    else toLevel();
  });

  if (begun) {
    return (
      <Ready
        begun={begun}
        backups={backups}
        onHome={() => logbookBegun()}
        onLog={() => logbookBegun("/sessions/choose")}
      />
    );
  }
  switch (screen) {
    case "tiles":
      return (
        <Tiles
          said={afterErasing ? texts("Erased") : undefined}
          tile={tile}
          onTile={(to) => keep({ tile: to })}
          onDone={() => keep({ screen: "choice" })}
        />
      );
    case "choice":
      return (
        <>
          <Choice onNew={() => void begin()} />
          {givingUp && <GiveUpCopy onClose={() => setGivingUp(false)} onDone={toLevel} />}
        </>
      );
    case "level": {
      const marked = declaredSkills(skills, [], today, "").length;
      const loads = START_LIFTS.filter((lift) => maxes[lift]?.trim()).length;
      return (
        <Level
          sex={sex}
          onSex={(chosen) => keep({ sex: chosen })}
          missed={missed}
          skills={
            skills.length
              ? texts(skills.length > 1 ? "Level.Skills.Other" : "Level.Skills.One", `${skills.length}`, `${marked}`)
              : null
          }
          maxes={loads ? counted("Level.Maxes.One", "Level.Maxes.Other", loads) : null}
          onSkills={() => keep({ screen: "skills" })}
          onMaxes={() => keep({ screen: "maxes" })}
          busy={busy}
          onContinue={finish}
        />
      );
    }
    case "backups":
      return (
        <TurnOn
          without={backupTexts("Without")}
          onWithout={() => run(() => write().then(ready))}
          prepare={write}
          onTurnedOn={ready}
        />
      );
    case "skills":
      return <Skills ticked={skills} onChange={(ticked) => keep({ skills: ticked })} onDone={toLevel} />;
    case "maxes":
      return (
        <Maxes
          loads={maxes}
          today={today}
          refused={refused}
          onChange={(loads) => keep({ maxes: loads })}
          onDone={leaveMaxes}
        />
      );
  }
}

export default page(START, Start, { alone: true });
