import { page } from "../page";
import { common } from "../texts/texts";
import { NoScreen } from "./NoScreen";

function Profile() {
  return (
    <div className="stack">
      <h1>{common("Nav.Profile")}</h1>
      <NoScreen icon="i-profile" />
    </div>
  );
}

export default page("/profile", Profile);
