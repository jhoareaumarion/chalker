import type { ReactNode } from "react";
import { useToday } from "../../clock";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { useData } from "../../data/useData";
import { focusTitle, open } from "../../navigation";
import { addDays } from "../../rules/days";
import { readLastCopy } from "../../site-copy/copying";
import { useStore } from "../../store";
import { deletionSeen, isSwitched, isUndone, readNotThere, readSwitched, undoneSeen } from "../../switch/after";
import { offerPutOff } from "../../switch/offer";
import { where } from "../../switch/switch";
import { dayText, localDay, texts, undoneText } from "../../switch/words";

/** The dumps of the server are kept that long after the deletion. */
const DUMPS_DAYS = 14;

/** The offer to leave the site (1b), then what became of it, once each, on Accueil (10d and 15a). */
export function SwitchNotices() {
  const row = useData(readSwitched);
  const site = useStore(where)?.site ?? null;
  useStore(deletionSeen);
  useStore(undoneSeen);
  if (row === undefined) return null;
  if (!row?.switchedAt && (site === null || site.state === "open")) return <Offer />;
  if (!site || !row) return null;
  if (isUndone(row, site)) return undoneSeen.is(row.switchedAt ?? "") ? null : <Undone at={row.switchedAt ?? ""} />;
  if (!isSwitched(row, site) || site.state !== "deleted" || site.deletedAt === null) return null;
  const { deletedAt } = site;
  if (deletionSeen.is(deletedAt)) return null;
  return (
    <Notice title={texts("Deleted")} note={texts("Deleted.Note", dayText(addDays(localDay(deletedAt), DUMPS_DAYS)))}>
      <Seen onSeen={() => deletionSeen.see(deletedAt)} />
    </Notice>
  );
}

/** Only for a logbook that came from the site: nobody else is asked about it. */
function Offer() {
  const copy = useData(readLastCopy);
  const today = useToday();
  useStore(offerPutOff);
  if (!copy || offerPutOff.is(today)) return null;
  return (
    <Notice title={texts("Offer")} note={texts("Offer.Note")}>
      <Button
        look="ghost"
        small
        onClick={() => {
          offerPutOff.put(today);
          focusTitle(); // the button has gone
        }}
      >
        {texts("Later")}
      </Button>
      <Button small onClick={() => open("/switch")}>
        {texts("Offer.How")}
      </Button>
    </Notice>
  );
}

function Undone({ at }: { at: string }) {
  const notThere = useData(readNotThere);
  if (!notThere) return null;
  const count = notThere.sessions.length;
  return (
    <Notice title={texts("Undone")} note={undoneText(count, notThere.since)}>
      {count === 0 ? (
        <Seen onSeen={() => undoneSeen.see(at)} />
      ) : (
        <Button small onClick={() => open("/switch/to-note")}>
          {texts(count === 1 ? "Undone.See.One" : "Undone.See.Other")}
        </Button>
      )}
    </Notice>
  );
}

const Seen = ({ onSeen }: { onSeen: () => void }) => (
  <Button
    small
    onClick={() => {
      onSeen();
      focusTitle(); // the button has gone
    }}
  >
    {texts("Seen")}
  </Button>
);

const Notice = ({ title, note, children }: { title: string; note: string; children: ReactNode }) => (
  <div className="alert" role="status">
    <Icon name="i-info" />
    <div className="alert-body row-main stack-sm">
      <p className="alert-title">{title}</p>
      <p>{note}</p>
      <div className="title-row">{children}</div>
    </div>
  </div>
);
