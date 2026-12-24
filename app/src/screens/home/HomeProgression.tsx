import { ForceTile } from "../../components/ForceTile";
import { MusclesTile } from "../../components/MusclesTile";
import { SkillsTile } from "../../components/SkillsTile";
import type { Skillset } from "../../components/skillset";
import { TextLink } from "../../components/TextLink";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { type HomeMuscles, type HomeSkill, homeGainPercent } from "../../rules/home-progression";
import type { HomeStrength } from "../../rules/home-strength";
import { muscleCardNames, muscleCardOf } from "../../rules/muscle-card";
import { type Skill, skillFull } from "../../rules/skill-catalogue";
import { skillsetName } from "../../texts/texts";
import { prChoiceAddress } from "../plan/addresses";
import { kilograms, muscleTexts, skillPageTexts, texts } from "./texts";

export interface HomeForce {
  strength: HomeStrength;
  /** The name of its lift. */
  lift: string;
  /** The plan that already holds the PR to attempt. */
  planned: { readonly sessionId: string; readonly on: Day } | null;
}

export interface HomeProgressionProps {
  /** Null without a record. */
  force: HomeForce | null;
  skills: HomeSkill;
  muscles: HomeMuscles;
}

/** « Progression »: where I stand and the next step, for the lifts, the skills and the muscles; always shown. */
export function HomeProgression({ force, skills, muscles }: HomeProgressionProps) {
  return (
    <section className="stack-sm" aria-labelledby="h-prog">
      <div className="title-row">
        <h2 id="h-prog">{texts("Progression.Title")}</h2>
      </div>
      <ul className="kpi-grid">
        <Force force={force} />
        <Skills skills={skills} />
        <Muscles muscles={muscles} />
      </ul>
    </section>
  );
}

function Force({ force }: { force: HomeForce | null }) {
  const label = texts("Progression.Force");
  if (!force) {
    return (
      <ForceTile
        href="#/prs"
        label={label}
        name={texts("Progression.Force.Aria.None")}
        subject={texts("Progression.Force.None")}
        value={texts("Forme.NoValue")}
        action={{ text: texts("Progression.Force.Record"), href: "#/prs/new" }}
      />
    );
  }
  const { strength, lift, planned } = force;
  const href = `#/lifts/${strength.liftId}`;
  const reps = texts(
    "Progression.Force.Reps",
    String(strength.kind === "attempt" ? strength.best.reps : strength.reps),
  );
  if (strength.kind === "latest") {
    const load = kilograms(strength.loadKg);
    return (
      <ForceTile
        href={href}
        label={label}
        name={texts("Progression.Force.Aria.Latest", lift, reps, load)}
        subject={texts("Progression.Force.LatestOf", lift, reps)}
        value={texts("Progression.Force.Load", load)}
      />
    );
  }
  if (strength.kind === "retest") {
    const load = kilograms(strength.loadKg);
    const months = String(strength.months);
    return (
      <ForceTile
        href={href}
        label={label}
        name={texts("Progression.Force.Aria.Retest", reps, lift, load, months)}
        lift={lift}
        subject={texts("Progression.Force.RetestOf", lift, reps, months)}
        value={texts("Progression.Force.Load", load)}
        action={{
          text: texts("Progression.Force.Retest"),
          href: `#${prChoiceAddress(strength.liftId, strength.reps)}`,
          name: texts("Progression.Force.Retest.Label", reps, lift),
        }}
      />
    );
  }
  const { best, others, retests } = strength;
  const record = kilograms(best.prKg);
  const estimate = kilograms(best.estimateKg);
  const gain = texts("Progression.Force.Gain", String(homeGainPercent(best)));
  const when = planned
    ? texts("Progression.Force.Aria.Planned", frenchDay(planned.on, texts("Progression.Force.Aria.PlannedDate")))
    : "";
  let more: string | null = null;
  if (others > 0) {
    more = texts(others === 1 ? "Progression.Force.Others.One" : "Progression.Force.Others.Many", String(others));
  } else if (retests > 0) {
    more = texts("Progression.Force.Retests", String(retests));
  }
  return (
    <ForceTile
      href={href}
      label={label}
      name={
        texts("Progression.Force.Aria.Attempt", lift, reps, record, estimate, gain) +
        when +
        texts("Progression.Force.Aria.Lift")
      }
      lift={lift}
      subject={texts("Progression.Force.Of", lift, reps)}
      value={texts("Progression.Force.Estimate", record, estimate)}
      gain={gain}
      {...(more && { more: <TextLink href="#/prs/attempts">{more}</TextLink> })}
      action={
        planned
          ? {
              text: texts("Progression.Force.Planned", frenchDay(planned.on, texts("Progression.Force.PlannedDate"))),
              href: `#/sessions/${planned.sessionId}`,
              icon: "i-check",
            }
          : {
              text: texts("Progression.Force.Plan"),
              href: `#${prChoiceAddress(strength.liftId, best.reps)}`,
              name: texts("Progression.Force.Plan.Label", lift),
            }
      }
    />
  );
}

const units = {
  reps: "Reps",
  repsPerLeg: "RepsPerLeg",
  seconds: "Seconds",
  metres: "Metres",
  climbs: "Climbs",
} as const;

/** « 3/5 reps »: the best set against the goal. */
function fraction(skill: Skill, level: number) {
  const full = skillFull(skill);
  const count = full === 1 ? "One" : "Other";
  return `${level}/${skillPageTexts(`Goal.Short.${units[skill.goal?.unit ?? "reps"]}.${count}`, String(full))}`;
}

function Skills({ skills: { achieved, total, next, best } }: { skills: HomeSkill }) {
  const label = texts("Progression.Skills");
  const counts = [String(achieved), String(total)] as const;
  const value = texts("Forme.Sessions.Ratio", ...counts);
  if (!next) {
    const name = texts("Progression.Skills.Aria.All", ...counts);
    return <SkillsTile href="#/skills" label={label} name={name} value={value} />;
  }
  const skillset = skillsetName(next.skillset);
  const set = best === null ? null : fraction(next, best);
  const reached = set === null ? "" : texts("Progression.Skills.Aria.Best", set);
  return (
    <SkillsTile
      href={`#/skills/tree/${next.skillset}`}
      label={label}
      name={texts("Progression.Skills.Aria", ...counts, next.name, reached, skillset)}
      value={value}
      next={{
        skill: next.name,
        skillset: next.skillset as Skillset,
        ...(best !== null && { levels: next.levels.map((step) => (step <= best ? "done" : "empty")) }),
      }}
      note={
        set === null ? texts("Progression.Skills.Start", skillset) : texts("Progression.Skills.Best", skillset, set)
      }
    />
  );
}

/** The key is checked by the reader: a muscle without a name stops there. */
const muscleText = (key: string) => muscleTexts(key as Parameters<typeof muscleTexts>[0]);

function Muscles({ muscles }: { muscles: HomeMuscles }) {
  const { hasSessions, historyDays, provisional, priority, toStrengthen } = muscles;
  const nothing = muscleTexts(hasSessions ? "Review.Nothing" : "Review.NoSession");
  const days = provisional ? ` ${texts("Progression.Muscles.Days", String(historyDays))}` : "";
  const shown = priority &&
    toStrengthen && {
      muscles: muscleCardOf(priority, "Muscles", muscleText).muscles,
      title: texts("Progression.Muscles.ToStrengthen"),
    };
  return (
    <MusclesTile
      href="#/muscles"
      label={texts("Progression.Muscles")}
      name={
        toStrengthen
          ? texts("Progression.Muscles.Aria", muscleCardNames(toStrengthen, muscleText))
          : texts("Progression.Muscles.Aria.Empty", nothing)
      }
      {...(provisional && { tag: muscleTexts("Review.Provisional") })}
      {...(shown && { priority: shown })}
      text={toStrengthen ? muscleCardNames(toStrengthen.slice(0, 2), muscleText) : nothing}
      {...(toStrengthen &&
        toStrengthen.length > 2 && { more: texts("Progression.Muscles.More", String(toStrengthen.length - 2)) })}
      {...(hasSessions && { note: texts("Progression.Muscles.Note") + days })}
    />
  );
}
