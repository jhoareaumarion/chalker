import { useEffect } from "react";
import { openSite } from "../../account/account";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { BACK } from "../../navigation";
import { page } from "../../page";
import type { Database } from "../../storage/database";
import { readNotThere, readSwitched, undoneSeen } from "../../switch/after";
import { dayOf, sessionRow, texts } from "../../switch/words";
import { partTextOfTheApp } from "../import/CopyScreens";

async function read(data: Database) {
  const { sessions, since } = await readNotThere(data);
  const movements = await allMovements(data);
  const row = await readSwitched(data);
  return {
    since,
    switchedAt: row?.switchedAt ?? null,
    rows: sessions.map((one) => ({ id: one.id, ...sessionRow(one, movements, partTextOfTheApp) })),
  };
}

/** What to note again on the site, by hand, after a switch that was undone (15b). */
function ToNote() {
  const noted = useData(read);
  const switchedAt = noted?.switchedAt ?? null;
  useEffect(() => {
    if (switchedAt !== null) undoneSeen.see(switchedAt);
  }, [switchedAt]);
  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={texts("ToNote")} />
        {noted && <p>{noted.since === null ? texts("ToNote.All") : texts("ToNote.Since", dayOf(noted.since))}</p>}
      </div>
      {noted && (
        <List>
          {noted.rows.map(({ id, day, parts }) => (
            <Row key={id} href={`#/sessions/${id}`} title={day} note={parts} />
          ))}
        </List>
      )}
      <ActionBar>
        <Button onClick={() => void openSite()}>{texts("Site.Open")}</Button>
      </ActionBar>
    </div>
  );
}

export default page("/switch/to-note", ToNote);
