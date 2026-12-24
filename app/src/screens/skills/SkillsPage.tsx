import { catalogues } from "../../catalogues";
import { BackTitle } from "../../components/BackTitle";
import { theSkillProgress } from "../../data/skills";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { SkillsView } from "./SkillsView";

/** The tree of a skillset of the athlete's data, of the first one of the tree for the tab. */
export function SkillsPage({ skillset = catalogues.skills.skillsets[0]?.key ?? "" }: { skillset?: string }) {
  const progress = useData(theSkillProgress);
  if (skillset !== "all" && !catalogues.skills.skillsets.some(({ key }) => key === skillset)) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Skills")} />
        <NoScreen icon="i-skills" />
      </div>
    );
  }
  return progress && <SkillsView catalogue={catalogues.skills} progress={progress} skillset={skillset} />;
}
