import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { useData } from "../../data/useData";
import { readLastCopy } from "../../site-copy/copying";
import { moment, texts } from "../../site-copy/words";
import { LogbookRows } from "../backup/LogbookRows";

/** « Ton carnet » of Profil: the copy of the site, and the backups (6 of carnet-du-site-ecrans.html). */
export function Logbook() {
  const copy = useData(readLastCopy);
  return (
    <section className="stack-sm" aria-labelledby="logbook">
      <SectionHead id="logbook" title={texts("Profile")} />
      <List>
        <Row
          href={copy ? "#/profile/site-copy" : "#/import/sign-in"}
          title={texts("Copy")}
          note={copy ? texts("Copy.Of", moment(copy.copiedAt)) : texts("Copy.None")}
        />
        <LogbookRows />
      </List>
    </section>
  );
}
