import { type MouseEvent, useState } from "react";
import { Alert } from "../../components/Alert";
import { LinkButton } from "../../components/LinkButton";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { ChangelogLink } from "../changelog/ChangelogLink";
import { ReportRow } from "../report/ReportRow";
import { texts } from "./texts";

/** Public, for the app and the site: no sign-in. Capacitor opens the address of another site in the browser. */
const ADDRESS = "https://chalker.hoareau-marion.eu/privacy";

/** Without a network the link opens nothing and says why. A network that leads nowhere is told by the browser. */
function usePrivacyPage() {
  const [offline, setOffline] = useState(false);
  const onClick = (event: MouseEvent) => {
    if (!navigator.onLine) event.preventDefault();
    setOffline(!navigator.onLine);
  };
  const problem = offline && (
    <Alert kind="error" icon="i-offline" role="alert" title={texts("Privacy.Offline")}>
      <p>{texts("Privacy.Offline.Note")}</p>
    </Alert>
  );
  return { link: { href: ADDRESS, onClick }, problem };
}

/** « Nouveautés », « Signaler un bug » and « Confidentialité », together as on the site. */
export function AppRows() {
  const { link, problem } = usePrivacyPage();
  return (
    <div className="stack-sm">
      <List>
        <ChangelogLink />
        <ReportRow />
        <Row {...link} title={texts("Privacy.Title")} note={texts("Privacy.Note")} />
      </List>
      {problem}
    </div>
  );
}

/** « Ce que Chalker fait de tes données », before leaving for a brand (2 of connecter-appli-ecrans.html). */
export function PrivacyLink() {
  const { link, problem } = usePrivacyPage();
  return (
    <>
      <LinkButton {...link} look="ghost" block>
        {texts("Privacy.Link")}
      </LinkButton>
      {problem}
    </>
  );
}
