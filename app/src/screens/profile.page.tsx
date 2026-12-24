import { page } from "../page";
import { common } from "../texts/texts";
import { ChangelogLink } from "./changelog/ChangelogLink";
import { NoScreen } from "./NoScreen";

function Profile() {
  return (
    <div className="stack">
      <h1>{common("Nav.Profile")}</h1>
      <NoScreen icon="i-profile" />
      <ChangelogLink />
    </div>
  );
}

export default page("/profile", Profile);
