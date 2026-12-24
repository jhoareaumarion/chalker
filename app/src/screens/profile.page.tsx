import { Alert } from "../components/Alert";
import { page } from "../page";
import { common } from "../texts/texts";
import { ChangelogLink } from "./changelog/ChangelogLink";
import { useNotice } from "./profile/notice";
import { ProfileSections } from "./profile/ProfileSections";
import { Reset } from "./profile/Reset";

function Profile() {
  const notice = useNotice("/profile");
  return (
    <div className="stack-lg">
      <h1>{common("Nav.Profile")}</h1>
      {notice && (
        <Alert kind="success" role="status">
          {notice}
        </Alert>
      )}
      <ProfileSections />
      <ChangelogLink />
      <Reset />
    </div>
  );
}

export default page("/profile", Profile);
