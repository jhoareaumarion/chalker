import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { logbookBegun, START } from "../../logbook";
import { page } from "../../page";
import { texts } from "../../site-copy/words";
import { save } from "../../storage/database";
import { database } from "../../storage/storage";
import { athletes } from "../../storage/tables";

/** The first opening (1 of carnet-du-site-ecrans.html). */
function Start() {
  const [busy, setBusy] = useState(false);
  /** The settings of an athlete who has chosen nothing: with them, there is a logbook. */
  const begin = async () => {
    setBusy(true);
    try {
      const data = await database();
      await data.write(save(athletes, await data.athlete()));
      logbookBegun();
    } finally {
      setBusy(false);
    }
  };
  return (
    <div className="stack">
      <h1>{texts("Start.Title")}</h1>
      <div className="stack-sm">
        <p className="label">{texts("Start.Have")}</p>
        <List flat name={texts("Start.Have")}>
          <Row
            href="#/import/sign-in"
            start={<Icon name="i-sessions" />}
            title={texts("Start.Site")}
            note={texts("Start.Site.Note")}
          />
          <Row
            href="#/restore"
            start={<Icon name="i-copy" />}
            title={texts("Start.Restore")}
            note={texts("Start.Restore.Note")}
          />
        </List>
      </div>
      <p className="muted">{texts("Start.New.Note")}</p>
      <ActionBar>
        <Button look="primary" busy={busy} onClick={() => void begin()}>
          {texts("Start.New")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page(START, Start, { alone: true });
