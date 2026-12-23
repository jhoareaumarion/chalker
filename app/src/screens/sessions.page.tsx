import { page } from "../page";
import { common } from "../texts/texts";
import { NoScreen } from "./NoScreen";

function Sessions() {
  return (
    <div className="stack">
      <h1>{common("Nav.Sessions")}</h1>
      <NoScreen icon="i-sessions" />
    </div>
  );
}

export default page("/sessions", Sessions);
