import { useEffect, useState } from "react";
import { useToday } from "../../clock";
import { type Begun, beginLogbook, declaredSkills, maxError, START_LIFTS } from "../../data/start";
import { erased, logbookBegun, START } from "../../logbook";
import { focusTitle, useBack } from "../../navigation";
import { page } from "../../page";
import { database } from "../../storage/storage";
import { useStore } from "../../store";
import { useAction } from "../prs/useAction";
import { Choice } from "./Choice";
import { type Arrival, forgetArrival, keepArrival, readArrival } from "./draft";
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
    run(async () => {
      const level = { sex, skills, maxes };
      // The offer of the backups (#1093) comes before this: what follows ends the arrival.
      const written = await beginLogbook(await database(), level, today, new Date().toISOString());
      forgetArrival();
      setBegun(written);
    });
  };

  // The tiles take back themselves (Tiles.tsx).
  useBack(!!begun || screen !== "tiles", () => {
    if (begun) logbookBegun();
    else if (screen === "choice") keep({ screen: "tiles" });
    else if (screen === "level") keep({ screen: "choice" });
    else toLevel();
  });

  if (begun) {
    return <Ready begun={begun} onHome={() => logbookBegun()} onLog={() => logbookBegun("/sessions/choose")} />;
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
      return <Choice onNew={toLevel} />;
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
