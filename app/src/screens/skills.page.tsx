import { page } from "../page";
import { SkillsPage } from "./skills/SkillsPage";

function Skills() {
  return <SkillsPage />;
}

export default page("/skills", Skills);
