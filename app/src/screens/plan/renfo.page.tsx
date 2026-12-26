import { type ReactNode, useEffect, useRef, useState } from "react";
import { catalogues } from "../../catalogues";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { FigurePictogram } from "../../components/FigurePictogram";
import { Gauge, type GaugeCell } from "../../components/Gauge";
import { Pick } from "../../components/Pick";
import { Picks } from "../../components/Picks";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { SkillsetPictogram } from "../../components/SkillsetPictogram";
import { type Skillset, skillsetClass } from "../../components/skillset";
import { theSkillProgress } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK, focusTitle, open, useBack } from "../../navigation";
import { page } from "../../page";
import { areaOfClass } from "../../rules/bookings";
import { RENFO_PLANNER_MAX_SKILLSETS } from "../../rules/renfo-planner-rules";
import type { Skill } from "../../rules/skill-catalogue";
import { type SkillProgress, skillProgressLevelOf, skillProgressStateOf } from "../../rules/skill-progress";
import {
  SKILL_RENFO_DEFAULT_AREA,
  type SkillsetChoice,
  skillRenfoChoose,
  skillRenfoSkills,
  skillRenfoSkillsets,
} from "../../rules/skill-renfo";
import { skillTextStanding } from "../../rules/skill-text";
import { skillsetName } from "../../texts/texts";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { preparing } from "../bookings/preparing";
import { proposalTexts as texts } from "../entry/proposal";
import { skillPageTexts } from "../skills/texts";
import { proposalAddress, RENFO_CHOICE } from "./addresses";

const { skills: tree, places } = catalogues;

/** The list with this one, or without it. */
const ticked = (all: readonly string[], key: string, on: boolean) =>
  on ? [...all, key] : all.filter((k) => k !== key);

/** Renfo.cshtml: the choices of a proposed Renfo, 1 or 2 skillsets, then 1 or 2 skills in each and the place. */
function Renfo() {
  const progress = useData(theSkillProgress);
  const [skillsets, setSkillsets] = useState<readonly string[]>([]);
  const [skills, setSkills] = useState<readonly string[]>([]);
  const [area, setArea] = useState(() => {
    const booked = preparing();
    return booked ? areaOfClass(booked) : SKILL_RENFO_DEFAULT_AREA;
  });
  const [showAchieved, setShowAchieved] = useState(false);
  const [choosing, setChoosing] = useState(false);
  const [refused, setRefused] = useState(false);

  // The frame does it for a page; here each step is one.
  const shown = useRef(false);
  useEffect(() => {
    if (shown.current === choosing) return;
    shown.current = choosing;
    scrollTo(0, 0);
    focusTitle();
  }, [choosing]);
  const turn = (to: boolean) => {
    setRefused(false);
    setChoosing(to);
  };
  useBack(choosing, () => turn(false));
  if (!progress) return null;

  const chosen = skillRenfoSkills(tree, progress, skillsets);
  const refuse = () => {
    setRefused(true);
    scrollTo(0, 0);
  };
  const submit = () => {
    if (!choosing || !chosen) return chosen ? turn(true) : refuse();
    // A skill of a skillset that is not chosen any more is left out.
    const offered = new Set(chosen.flatMap((each) => each.skills.map(({ key }) => key)));
    const kept = skillRenfoChoose(tree, progress, places, {
      skillsets: chosen.map(({ skillset }) => skillset.key),
      skills: skills.filter((key) => offered.has(key)),
      area,
    });
    if (!kept) return refuse();
    setRefused(false);
    open(proposalAddress({ skills: kept.map(({ key }) => key), types: {}, area }));
  };

  if (!choosing || !chosen) {
    return (
      <Step
        step={1}
        title={texts("Renfo.Skillsets.Title")}
        hint={texts("Renfo.Skillsets.Hint")}
        refused={refused && texts("Renfo.Skillsets.Error")}
        onSubmit={submit}
      >
        <fieldset className="field">
          <legend className="visually-hidden">{texts("Renfo.Skillsets.Title")}</legend>
          <Picks>
            {skillRenfoSkillsets(tree, progress).map((choice) => {
              const { key } = choice.skillset;
              const checked = skillsets.includes(key);
              return (
                <Pick
                  key={key}
                  name={skillsetName(key)}
                  skillset={key as Skillset}
                  picture={<SkillsetPictogram skillset={key as Skillset} />}
                  gauge={<Gauge cells={cellsOf(choice)} />}
                  note={
                    <>
                      {texts(
                        "Renfo.Skillsets.Progress",
                        String(choice.achieved),
                        String(choice.skillset.skills.length),
                      )}
                      {choice.started > 0 && (
                        <span className="visually-hidden">{`, ${texts("Tree.Started", String(choice.started))}`}</span>
                      )}
                    </>
                  }
                  checked={checked}
                  disabled={!checked && skillsets.length >= RENFO_PLANNER_MAX_SKILLSETS}
                  onChange={(on) => setSkillsets(ticked(skillsets, key, on))}
                />
              );
            })}
          </Picks>
        </fieldset>
        <Button type="submit" look="primary" block>
          {texts("Renfo.Skillsets.Submit")}
        </Button>
      </Step>
    );
  }

  const isAchieved = (skill: Skill) => progress.achieved.has(skill.key);
  return (
    <Step
      step={2}
      title={texts("Renfo.Skills.Title")}
      hint={texts("Renfo.Skills.Hint")}
      refused={refused && texts("Renfo.Skills.Error")}
      onSubmit={submit}
    >
      {chosen.some((each) => each.skills.some(isAchieved)) && (
        <Check checked={showAchieved} onChange={setShowAchieved}>
          {texts("Renfo.Skills.ShowAchieved")}
        </Check>
      )}
      {chosen.map(({ skillset, skills: offered }) => {
        const toWorkOn = offered.filter((skill) => !isAchieved(skill));
        // One that is ticked stays in sight: it is a part of the choice.
        const achieved = offered.filter((s) => isAchieved(s) && (showAchieved || skills.includes(s.key)));
        const picks = (of: readonly Skill[]) =>
          of.map((skill) => (
            <SkillPick
              key={skill.key}
              skill={skill}
              progress={progress}
              checked={skills.includes(skill.key)}
              onChange={(on) => setSkills(ticked(skills, skill.key, on))}
            />
          ));
        return (
          <fieldset key={skillset.key} className={`field ${skillsetClass(skillset.key as Skillset)}`}>
            <legend className="label">
              {skillsetName(skillset.key)}{" "}
              <span className="muted small num">{texts("Renfo.Skills.Count", String(toWorkOn.length))}</span>
            </legend>
            {toWorkOn.length === 0 && !showAchieved && <p className="muted">{texts("Renfo.Skills.AllAchieved")}</p>}
            {toWorkOn.length > 0 && <Picks look="row">{picks(toWorkOn)}</Picks>}
            {achieved.length > 0 && (
              <div className="achieved-group">
                <p className="eyebrow" id={`achieved-${skillset.key}`}>
                  {texts("Renfo.Skills.Achieved")}
                </p>
                <Picks look="row" labelledBy={`achieved-${skillset.key}`}>
                  {picks(achieved)}
                </Picks>
              </div>
            )}
          </fieldset>
        );
      })}
      <SegmentedChoice
        label={texts("Renfo.Place.Title")}
        options={places.all.flatMap((place) =>
          place.areas.map(({ key, name }) => ({
            value: key,
            text: place.areas.length > 1 ? `${place.name} · ${name}` : place.name,
          })),
        )}
        value={area}
        onChange={setArea}
      />
      <Button type="submit" look="primary" block>
        {texts("Renfo.Skills.Submit")}
      </Button>
      <Button block onClick={() => turn(false)}>
        {texts("Renfo.Back")}
      </Button>
    </Step>
  );
}

const cellsOf = ({ skillset, achieved, started }: SkillsetChoice): GaugeCell[] =>
  skillset.skills.map((_, i) => (i < achieved ? "done" : i < achieved + started ? "started" : "empty"));

interface SkillPickProps {
  skill: Skill;
  progress: SkillProgress;
  checked: boolean;
  onChange: (checked: boolean) => void;
}

function SkillPick({ skill, progress, checked, onChange }: SkillPickProps) {
  const state = skillProgressStateOf(progress, skill);
  return (
    <Pick
      name={skill.name}
      picture={<FigurePictogram movement={skill.key} />}
      note={skillTextStanding(skill, state, skillProgressLevelOf(progress, skill), skillPageTexts)}
      achieved={state === "achieved"}
      checked={checked}
      onChange={onChange}
    />
  );
}

interface StepProps {
  step: 1 | 2;
  title: string;
  hint: string;
  /** What is wrong with what was just chosen. */
  refused: string | false;
  onSubmit: () => void;
  children: ReactNode;
}

function Step({ step, title, hint, refused, onSubmit, children }: StepProps) {
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        onSubmit();
      }}
    >
      <ClassEyebrow>{texts("Renfo.Step", String(step))}</ClassEyebrow>
      <BackTitle href={BACK} title={title} />
      <p className="muted">{hint}</p>
      {refused && (
        <Alert kind="error" role="alert">
          {refused}
        </Alert>
      )}
      {children}
    </form>
  );
}

export default page(RENFO_CHOICE, Renfo);
