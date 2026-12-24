import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { BACK } from "../../navigation";
import { startTexts as texts } from "./words";

/** « Par où commencer ? » */
export function Choice({ onNew }: { onNew: () => void }) {
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Start.Title")} />
      {/* « Tu as déjà un carnet » comes here: the copy of the site (#1090), then a backup (#1094). */}
      <p className="muted">{texts("Start.New.Note")}</p>
      <ActionBar>
        <Button look="primary" onClick={onNew}>
          {texts("Start.New")}
        </Button>
      </ActionBar>
    </div>
  );
}
