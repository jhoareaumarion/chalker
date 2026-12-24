import { List } from "../components/List";
import { Row } from "../components/Row";
import { useData } from "../data/useData";
import { page } from "../page";
import { readLastCopy } from "../site-copy/copying";
import { moment, texts } from "../site-copy/words";
import { common } from "../texts/texts";

function Profile() {
  return (
    <div className="stack">
      <h1>{common("Nav.Profile")}</h1>
      <Logbook />
    </div>
  );
}

/** « Ton carnet »: the copy of the site, and the backups (6 of carnet-du-site-ecrans.html). */
function Logbook() {
  const copy = useData(readLastCopy);
  return (
    <section className="stack-sm">
      <h2>{texts("Profile")}</h2>
      <List>
        <Row
          href={copy ? "#/profile/site-copy" : "#/import/sign-in"}
          title={texts("Copy")}
          note={copy ? texts("Copy.Of", moment(copy.copiedAt)) : texts("Copy.None")}
        />
        <Row title={texts("Backups")} note={texts("Backups.Off")} />
      </List>
    </section>
  );
}

export default page("/profile", Profile);
