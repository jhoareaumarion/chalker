import { page } from "../page";
import { common } from "../texts/texts";
import { NoScreen } from "./NoScreen";

function Skills() {
  return (
    <div className="stack">
      <h1>{common("Nav.Skills")}</h1>
      <NoScreen icon="i-skills" />
    </div>
  );
}

export default page("/skills", Skills);
