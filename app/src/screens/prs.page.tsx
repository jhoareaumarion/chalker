import { page } from "../page";
import { common } from "../texts/texts";
import { NoScreen } from "./NoScreen";

function Prs() {
  return (
    <div className="stack">
      <h1>{common("Nav.Prs")}</h1>
      <NoScreen icon="i-prs" />
    </div>
  );
}

export default page("/prs", Prs);
