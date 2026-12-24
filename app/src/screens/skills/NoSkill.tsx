import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";

/** A page of a skill that is not there: the site answers « not found ». */
export function NoSkill() {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={common("Nav.Skills")} />
      <NoScreen icon="i-skills" />
    </div>
  );
}
