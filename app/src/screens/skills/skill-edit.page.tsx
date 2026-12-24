import { type FormEvent, useState } from "react";
import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { correctSkill, readSkill } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import type { SkillAchievement, SkillAchievementError } from "../../rules/skill-achievement";
import type { Skill } from "../../rules/skill-catalogue";
import { database } from "../../storage/storage";
import { componentTexts, skillsetName } from "../../texts/texts";
import { useAction } from "../prs/useAction";
import { AchievementFields } from "./AchievementFields";
import { openSkill } from "./fields";
import { NoSkill } from "./NoSkill";
import { SaveFailed } from "./SaveFailed";
import { skillPageTexts as texts } from "./texts";
import { useErrorFocus } from "./useErrorFocus";

// Edit.cshtml: another date or note for the saved level.

function Form({ skill, achievement }: { skill: Skill; achievement: SkillAchievement }) {
  const [date, setDate] = useState<string>(achievement.achievedOn);
  const [note, setNote] = useState(achievement.note ?? "");
  const [errors, setErrors] = useState<readonly SkillAchievementError[]>([]);
  const [failed, setFailed] = useState(false);
  const today = useToday();
  const { busy, run } = useAction();
  const form = useErrorFocus(errors);

  function send(event: FormEvent) {
    event.preventDefault();
    run(async () => {
      setFailed(false);
      try {
        const data = await database();
        const refused = await correctSkill(data, skill.key, date || null, note, today, new Date().toISOString());
        if (refused.length > 0) setErrors(refused);
        else openSkill(skill.key);
      } catch {
        // Nothing was written: the form stays, with what was typed.
        setFailed(true);
      }
    });
  }

  return (
    <form ref={form} className="stack-lg" noValidate onSubmit={send}>
      <div className="stack-sm">
        <p className="eyebrow">{skillsetName(skill.skillset)}</p>
        <BackTitle href={BACK} title={skill.name} />
      </div>
      {failed && <SaveFailed />}
      <AchievementFields date={date} note={note} today={today} errors={errors} onDate={setDate} onNote={setNote} />
      <ActionBar>
        <LinkButton look="ghost" href={BACK}>
          {componentTexts("Cancel")}
        </LinkButton>
        <Button type="submit" look="primary" icon="i-check" busy={busy}>
          {texts("Edit.Submit")}
        </Button>
      </ActionBar>
    </form>
  );
}

function Edit({ skill: key }: { skill: string }) {
  const read = useData(readSkill, key);
  const skill = catalogues.skills.byKey.get(key);
  if (!skill) return <NoSkill />;
  if (!read) return null;
  return read.achievement ? <Form skill={skill} achievement={read.achievement} /> : <NoSkill />;
}

export default page("/skills/:skill/edit", Edit);
