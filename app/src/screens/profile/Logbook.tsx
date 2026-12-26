import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { useData } from "../../data/useData";
import { readLastCopy } from "../../site-copy/copying";
import { moment, texts } from "../../site-copy/words";
import { useStore } from "../../store";
import { isSwitched, readSwitched } from "../../switch/after";
import { where } from "../../switch/switch";
import { dayText, texts as switchTexts } from "../../switch/words";
import { LogbookRows } from "../backup/LogbookRows";

/** « Ton carnet » of Profil: the copy of the site, and the backups (6 of carnet-du-site-ecrans.html, 10 of
 * passer-a-l-appli-ecrans.html). */
export function Logbook() {
  const copy = useData(readLastCopy);
  const row = useData(readSwitched);
  const site = useStore(where)?.site ?? null;
  // Made on this phone or on another one: the site is no logbook any more, and nothing is copied from it.
  const switched = isSwitched(row, site) || site?.state === "switched" || site?.state === "deleted";
  const deletionFrom = site?.deletionFrom ?? row?.deletionFrom ?? null;
  return (
    <section className="stack-sm" aria-labelledby="logbook">
      <SectionHead id="logbook" title={texts("Profile")} />
      <List>
        {switched ? (
          site?.state !== "deleted" && (
            <Row
              href="#/profile/site-copy"
              title={texts("Copy")}
              note={deletionFrom ? switchTexts("Readable", dayText(deletionFrom)) : null}
            />
          )
        ) : (
          <Row
            href={copy ? "#/profile/site-copy" : "#/import/sign-in"}
            title={texts("Copy")}
            note={copy ? texts("Copy.Of", moment(copy.copiedAt)) : texts("Copy.None")}
          />
        )}
        <LogbookRows />
      </List>
    </section>
  );
}
