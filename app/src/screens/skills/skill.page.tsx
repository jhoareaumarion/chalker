import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { readSkill, saveSkillLevel } from "../../data/skills";
import { useData } from "../../data/useData";
import { page } from "../../page";
import { database } from "../../storage/storage";
import { NoSkill } from "./NoSkill";
import { SkillView } from "./SkillView";

function Skill({ skill }: { skill: string }) {
  const read = useData(readSkill, skill);
  const today = useToday();
  if (!catalogues.skills.byKey.has(skill)) return <NoSkill />;
  return (
    read && (
      <SkillView
        catalogue={catalogues.skills}
        progress={read.progress}
        skill={read.key}
        achievement={read.achievement}
        today={today}
        onSave={async (form) => saveSkillLevel(await database(), skill, form, today, new Date().toISOString())}
      />
    )
  );
}

export default page("/skills/:skill", Skill);
