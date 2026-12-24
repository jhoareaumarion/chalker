import { catalogues } from "../../catalogues";
import { BackTitle } from "../../components/BackTitle";
import { allAchievements } from "../../data/shared";
import { theSkillProgress } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import type { Database } from "../../storage/database";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { SkillView } from "./SkillView";

async function readSkill(data: Database, key: string) {
  const achievement = (await allAchievements(data)).find((a) => a.skillKey === key) ?? null;
  return { key, progress: await theSkillProgress(data), achievement };
}

function Skill({ skill }: { skill: string }) {
  const read = useData(readSkill, skill);
  if (!catalogues.skills.byKey.has(skill)) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Skills")} />
        <NoScreen icon="i-skills" />
      </div>
    );
  }
  return (
    read && (
      <SkillView
        catalogue={catalogues.skills}
        progress={read.progress}
        skill={read.key}
        achievement={read.achievement}
      />
    )
  );
}

export default page("/skills/:skill", Skill);
