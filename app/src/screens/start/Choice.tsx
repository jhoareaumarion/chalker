import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { BACK } from "../../navigation";
import { texts as siteTexts } from "../../site-copy/words";
import { startTexts as texts } from "./words";

/** « Par où commencer ? » */
export function Choice({ onNew }: { onNew: () => void }) {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Start.Title")} />
      <div className="stack-sm arr-rows">
        <p className="label">{siteTexts("Start.Have")}</p>
        <List flat name={siteTexts("Start.Have")}>
          <Row
            href="#/import/sign-in"
            start={<Icon name="i-sessions" />}
            title={siteTexts("Start.Site")}
            note={siteTexts("Start.Site.Note")}
          />
          <Row
            href="#/restore"
            start={<Icon name="i-copy" />}
            title={siteTexts("Start.Backup")}
            note={siteTexts("Start.Backup.Note")}
          />
        </List>
      </div>
      <p className="muted">{texts("Start.New.Note")}</p>
      <ActionBar>
        <Button look="primary" onClick={onNew}>
          {texts("Start.New")}
        </Button>
      </ActionBar>
    </div>
  );
}
