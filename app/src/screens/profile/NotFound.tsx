import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import { common } from "../../texts/texts";
import { NoScreen } from "../NoScreen";

/** A weight that is not there, or that cannot be changed here. */
export function NotFound() {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={common("App.Name")} />
      <NoScreen icon="i-info" />
    </div>
  );
}
