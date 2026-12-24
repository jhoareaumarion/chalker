import { type FormEvent, useId, useLayoutEffect, useRef, useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { Card } from "../../components/Card";
import { DefinitionList } from "../../components/DefinitionList";
import { Icon } from "../../components/Icon";
import { LevelSlider } from "../../components/LevelSlider";
import { LinkButton } from "../../components/LinkButton";
import { MiniTree, type MiniTreeLink } from "../../components/MiniTree";
import { MoreFields } from "../../components/MoreFields";
import { SkillBadge } from "../../components/SkillBadge";
import { type Skillset, skillsetClass } from "../../components/skillset";
import { BACK, focusTitle, open, useBack } from "../../navigation";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import type { SkillAchievement, SkillAchievementError } from "../../rules/skill-achievement";
import type { SkillCatalogue } from "../../rules/skill-catalogue";
import {
  SKILL_MODEL_CHEERS,
  type SkillModelPost,
  type SkillModelRow,
  skillModelLoad,
  skillModelSavedPosition,
  skillModelStatus,
} from "../../rules/skill-page";
import type { SkillProgress } from "../../rules/skill-progress";
import {
  skillTextFirstLevel,
  skillTextLongGoal,
  skillTextSet,
  skillTextSliderWords,
  skillTextState,
} from "../../rules/skill-text";
import { common, componentTexts, skillsetName } from "../../texts/texts";
import { useAction } from "../prs/useAction";
import { AchievementFields } from "./AchievementFields";
import { SaveFailed } from "./SaveFailed";
import { drawnState, skillPageTexts as texts } from "./texts";
import { useErrorFocus } from "./useErrorFocus";

export interface SkillViewProps {
  catalogue: SkillCatalogue;
  progress: SkillProgress;
  /** The key of a skill of the catalogue. */
  skill: string;
  /** The saved level of this skill, with its date and note. */
  achievement: SkillAchievement | null;
  today: Day;
  /** Saves what the slider says, when there is something to save. */
  onSave: (form: {
    position: number;
    date: Day | null;
    note: string | null;
    confirmed: boolean;
  }) => Promise<SkillModelPost>;
}

/** What is being entered. `of` is the saved level it was started from: a change of it starts over. */
interface Draft {
  of: string | null;
  /** Null until the slider moves: the saved one. */
  position: number | null;
  /** Null until the field is touched: today. */
  date: string | null;
  note: string;
  errors: readonly SkillAchievementError[];
  /** A locked skill: the question before saving it, with the note as it would be saved. */
  confirming: { note: string | null } | null;
}

const draftOf = (of: string | null): Draft => ({
  of,
  position: null,
  date: null,
  note: "",
  errors: [],
  confirming: null,
});

/** Skill.cshtml: one skill, the athlete's state, the slider of their level, what comes before and after it. */
export function SkillView({ catalogue, progress, skill: key, achievement, today, onSave }: SkillViewProps) {
  const supportId = useId();
  const mineId = useId();
  const saved = achievement?.updatedAt ?? null;
  const [entered, setEntered] = useState(() => draftOf(saved));
  const draft = entered.of === saved ? entered : draftOf(saved);
  /** The level that was just raised, and the line drawn for it. */
  const [marked, setMarked] = useState<{ of: string; cheer: number }>();
  const [failed, setFailed] = useState(false);
  const { busy, run } = useAction();
  const form = useErrorFocus(entered.errors);
  const announced = marked && marked.of === saved ? marked : undefined;
  const confirming = draft.confirming !== null;
  useBack(confirming, () => {
    setFailed(false);
    setEntered(draftOf(saved));
  });
  // Each of the two is a page of the site: it starts at its top, on its title.
  const step = confirming ? "confirm" : (announced?.of ?? "page");
  const shown = useRef(step);
  useLayoutEffect(() => {
    if (shown.current === step) return;
    const former = shown.current;
    shown.current = step;
    if (step === "page" && former !== "confirm") return;
    scrollTo(0, 0);
    focusTitle();
  }, [step]);

  const model = skillModelLoad(catalogue, progress, key);
  if (!model) return null;
  const { skill, state, level, requires, missing, leadsTo, unlocked } = model;
  const skillset = skill.skillset as Skillset;
  const date = achievement && frenchDay(achievement.achievedOn, "d MMMM yyyy");
  const position = draft.position ?? skillModelSavedPosition(skill, level);
  const day = draft.date ?? today;
  const change = (changed: Partial<Draft>) => setEntered({ ...draft, ...changed });

  function send(note: string | null, confirmed: boolean) {
    run(async () => {
      setFailed(false);
      let post: SkillModelPost;
      try {
        post = await onSave({ position, date: day || null, note, confirmed });
      } catch {
        // Nothing was written: the form stays, with what was typed.
        return setFailed(true);
      }
      if (post.outcome === "errors") return change({ errors: post.errors, confirming: null });
      if (post.outcome === "confirm") return change({ errors: [], confirming: { note: post.note } });
      if (post.outcome === "save") {
        const cheer = 1 + Math.floor(Math.random() * SKILL_MODEL_CHEERS);
        return setMarked(post.raised ? { of: post.achievement.updatedAt, cheer } : undefined);
      }
      setEntered(draftOf(saved));
      setMarked(undefined);
      // « Not yet » on a saved level: the question is a page of its own.
      if (post.outcome === "remove") open(`/skills/${key}/remove`);
      else scrollTo(0, 0);
    });
  }

  const missingList = (
    <ul>
      {missing.map((row) => (
        <li key={row.skill.key}>
          {row.skill.name}
          {row.level !== null && ` (${row.level}/${row.skill.levels.at(-1)})`}
        </li>
      ))}
    </ul>
  );

  if (draft.confirming) {
    const { note } = draft.confirming;
    return (
      <form
        className="stack-lg"
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          send(note, true);
        }}
      >
        <BackTitle
          href={BACK}
          title={texts("Confirm.Title", skillTextSet(skill, skill.levels[position - 1] ?? 0, texts), skill.name)}
        />
        {failed && <SaveFailed />}
        <Alert kind="warn" icon="i-lock" title={texts("Confirm.Missing", String(missing.length))}>
          {missingList}
        </Alert>
        <p>{texts("Confirm.Text")}</p>
        <Card>
          <DefinitionList
            items={[
              { term: texts("Field.Date"), value: frenchDay(day, "d MMMM yyyy") },
              { term: texts("Field.Note"), value: note ?? texts("Note.None") },
            ]}
          />
        </Card>
        <ActionBar>
          <LinkButton look="ghost" href={BACK}>
            {componentTexts("Cancel")}
          </LinkButton>
          <Button type="submit" look="primary" icon="i-check" busy={busy}>
            {texts("Confirm.Submit")}
          </Button>
        </ActionBar>
      </form>
    );
  }

  const best = (value: number | null) =>
    value !== null && value < (skill.levels.at(-1) ?? 0) ? { level: String(value) } : {};
  const link = (row: SkillModelRow): MiniTreeLink => ({
    href: `#/skills/${row.skill.key}`,
    name: row.skill.name,
    state: drawnState(row.state),
    word: skillTextState(row.skill, row.state, texts),
    skillset: row.skill.skillset as Skillset,
    ...((row.state === "firstRep" || row.state === "inProgress") && { level: String(row.level) }),
    ...(row.skill.skillset !== skill.skillset && { from: skillsetName(row.skill.skillset) }),
  });
  const words = skillTextSliderWords(skill, texts);
  const unit = skill.goal?.unit ?? "reps";
  const names = unlocked.map((other) => other.name);
  return (
    <div className="stack-lg">
      <div className={`stack-sm ${skillsetClass(skillset)}`}>
        <a className="text-link" href={`#/skills/tree/${skillset}`}>
          <Icon name="i-back" small /> {common("Nav.Skills")}
        </a>
        <p className="eyebrow">{skillsetName(skillset)}</p>
        <h1>{skill.name}</h1>
        <p className={`state is-${drawnState(state)}`}>
          <SkillBadge state={drawnState(state)} {...best(level)} /> {skillModelStatus(skill, state, level, date, texts)}
        </p>
        {skill.goal && (
          <p className="goal">
            {texts("Goal.Label")}
            {"\u00a0: "}
            <strong className="num">{skillTextLongGoal(skill.goal, texts)}</strong>
          </p>
        )}
      </div>
      {announced && level !== null && (
        <Alert
          kind="success"
          role="status"
          title={
            state === "achieved"
              ? texts("Marked.Title", skill.name)
              : state === "firstRep"
                ? skillTextFirstLevel("Marked.First", skill, texts)
                : texts("Marked.Level", skillTextSet(skill, level, texts))
          }
        >
          <p>{texts(`Cheer.${announced.cheer}`)}</p>
          {state !== "achieved" && skill.goal && (
            <p>
              {texts("Goal.Label")}
              {"\u00a0: "}
              {skillTextLongGoal(skill.goal, texts)}
              {"."}
            </p>
          )}
          {state === "achieved" && names.length > 0 && (
            <p>{texts(`Marked.Unlocked.${names.length === 1 ? "One" : "Other"}`, names.join(", "))}</p>
          )}
          {missing.length > 0 && <p>{texts("Marked.Unchanged")}</p>}
        </Alert>
      )}
      <form
        ref={form}
        className={`stack ${skillsetClass(skillset)}`}
        noValidate
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          send(draft.note, false);
        }}
      >
        {failed && <SaveFailed />}
        {state === "locked" && (
          <Alert kind="warn" icon="i-lock">
            {texts("Mark.Locked", String(missing.length))}
          </Alert>
        )}
        <Card gap="md">
          <LevelSlider
            label={texts(unit === "reps" ? "Level.Field" : `Level.Field.${unit[0]?.toUpperCase()}${unit.slice(1)}`)}
            levels={words.map((said, at) => ({ mark: String(skill.levels[at - 1] ?? 0), words: said }))}
            value={position}
            onChange={(moved) => change({ position: moved })}
          />
        </Card>
        <Button type="submit" look="primary" block icon="i-check" busy={busy}>
          {texts("Level.Save")}
        </Button>
        {/* Folded again after a save, opened when a field is refused: the key draws it anew. */}
        <MoreFields
          key={`${saved} ${draft.errors.length > 0}`}
          summary={texts("Mark.Other")}
          open={draft.errors.length > 0}
        >
          <AchievementFields
            date={day}
            note={draft.note}
            today={today}
            errors={draft.errors}
            onDate={(value) => change({ date: value })}
            onNote={(value) => change({ note: value })}
          />
        </MoreFields>
      </form>
      <MiniTree
        skill={{ name: skill.name, state: drawnState(state), skillset, ...best(level) }}
        requires={requires.map(link)}
        leadsTo={leadsTo.map(link)}
      />
      {skill.supportedBy.length > 0 && (
        <Card gap="md" labelledBy={supportId}>
          <h2 id={supportId} className="eyebrow">
            {texts("Support.Title")}
          </h2>
          <ul>
            {skill.supportedBy.map(({ movement }) => (
              <li key={movement}>{movement}</li>
            ))}
          </ul>
        </Card>
      )}
      {achievement && level !== null && (
        <Card gap="md" labelledBy={mineId}>
          <h2 id={mineId} className="eyebrow">
            {texts("Mine.Title")}
          </h2>
          <dl className="dl">
            <dt>{texts("Field.Level")}</dt>
            <dd>{texts("Level.Words", skillTextSet(skill, level, texts), skillTextState(skill, state, texts))}</dd>
            <dt>{texts("Field.AchievedOn")}</dt>
            <dd>{date}</dd>
            <dt>{texts("Field.Note")}</dt>
            <dd>{achievement.note ?? <span className="muted">{texts("Note.None")}</span>}</dd>
          </dl>
          <ButtonRow>
            <LinkButton href={`#/skills/${key}/edit`} icon="i-edit">
              {texts("Mine.Edit")}
            </LinkButton>
            <LinkButton href={`#/skills/${key}/remove`} look="danger" icon="i-x">
              {texts("Mine.Remove")}
            </LinkButton>
          </ButtonRow>
        </Card>
      )}
    </div>
  );
}
