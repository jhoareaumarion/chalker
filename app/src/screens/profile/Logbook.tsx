import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { useData } from "../../data/useData";
import { readLastCopy } from "../../site-copy/copying";
import { moment, texts } from "../../site-copy/words";
import { useStore } from "../../store";
import { isSwitched, isUndone, readSwitched } from "../../switch/after";
import { where } from "../../switch/switch";
import { dayOf, dayText, texts as switchTexts } from "../../switch/words";
import { LogbookRows } from "../backup/LogbookRows";

/** « Ton carnet » of Profil: the site, and the backups (1a, 10 and 15c of passer-a-l-appli-ecrans.html). */
export function Logbook() {
  const copy = useData(readLastCopy);
  const row = useData(readSwitched);
  const site = useStore(where)?.site ?? null;
  // Made on this phone or on another one: the site is no logbook any more, and nothing is copied from it.
  const switched = isSwitched(row, site) || site?.state === "switched" || site?.state === "deleted";
  const deletionFrom = site?.deletionFrom ?? row?.deletionFrom ?? null;
  const note =
    isUndone(row, site) && site?.undone
      ? switchTexts("Offer.Undone", dayOf(site.undone.at))
      : copy
        ? texts("Copy.Of", moment(copy.copiedAt))
        : switchTexts("Offer.Profile");
  return (
    <section className="stack-sm" aria-labelledby="logbook">
      <SectionHead id="logbook" title={texts("Profile")} />
      <List>
        {switched
          ? site?.state !== "deleted" && (
              <Row
                href="#/profile/site-copy"
                title={texts("Copy")}
                note={deletionFrom ? switchTexts("Readable", dayText(deletionFrom)) : null}
              />
            )
          : // Without a logbook on the site, there is nothing to leave.
            site?.state !== "none" && <Row href="#/switch" title={switchTexts("Title")} note={note} />}
        <LogbookRows />
      </List>
    </section>
  );
}
