import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { DefinitionList } from "../../components/DefinitionList";
import { LinkButton } from "../../components/LinkButton";
import { readSkill, removeSkill } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import { frenchDay } from "../../rules/french";
import { removeModelFind } from "../../rules/skill-page";
import { skillProgressLevelOf, skillProgressStateAt } from "../../rules/skill-progress";
import { skillTextSet, skillTextState } from "../../rules/skill-text";
import { database } from "../../storage/storage";
import { componentTexts } from "../../texts/texts";
import { useAction } from "../prs/useAction";
import { openSkill } from "./fields";
import { NoSkill } from "./NoSkill";
import { skillPageTexts as texts } from "./texts";

// Remove.cshtml: it asks first.

function Remove({ skill: key }: { skill: string }) {
  const read = useData(readSkill, key);
  const { busy, run } = useAction();
  const skill = catalogues.skills.byKey.get(key);
  if (!skill) return <NoSkill />;
  if (!read) return null;
  const { progress, achievement } = read;
  const level = skillProgressLevelOf(progress, skill);
  if (!achievement || level === null) return <NoSkill />;
  const { after, hasFollowers } = removeModelFind(catalogues.skills, progress, skill);
  const warning = texts(
    "Remove.Warning",
    skill.name,
    texts(after === "available" ? "State.Available" : "State.Locked"),
  );
  const remove = () =>
    run(async () => {
      await removeSkill(await database(), key);
      openSkill(key);
    });
  return (
    <div className="stack-lg">
      <BackTitle href={BACK} title={texts("Remove.Title", skill.name)} />
      <Card>
        <DefinitionList
          items={[
            {
              term: texts("Field.Level"),
              value: texts(
                "Level.Words",
                skillTextSet(skill, level, texts),
                skillTextState(skill, skillProgressStateAt(skill, level), texts),
              ),
            },
            { term: texts("Field.AchievedOn"), value: frenchDay(achievement.achievedOn, "d MMMM yyyy") },
            ...(achievement.note === null ? [] : [{ term: texts("Field.Note"), value: achievement.note }]),
          ]}
        />
      </Card>
      <Alert kind="warn">{hasFollowers ? `${warning} ${texts("Remove.Followers")}` : warning}</Alert>
      <ActionBar>
        <LinkButton look="ghost" href={BACK}>
          {componentTexts("Cancel")}
        </LinkButton>
        <Button look="danger-solid" icon="i-x" busy={busy} onClick={remove}>
          {texts("Mine.Remove")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page("/skills/:skill/remove", Remove);
