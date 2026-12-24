import { ActionBar } from "../../components/ActionBar";
import { Button } from "../../components/Button";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import type { Begun } from "../../data/start";
import { counted, startTexts as texts } from "./words";

/** « Ton carnet est prêt »: what it begins with. */
export function Ready({ begun, onHome, onLog }: { begun: Begun; onHome: () => void; onLog: () => void }) {
  return (
    <div className="stack">
      <h1>{texts("Ready.Title")}</h1>
      <List>
        <Row
          title={texts("Ready.Skills")}
          note={begun.skills ? texts("Ready.Skills.Count", String(begun.skills)) : texts("Ready.Skills.None")}
        />
        <Row
          title={texts("Ready.Maxes")}
          note={begun.maxes ? counted("Ready.Maxes.One", "Ready.Maxes.Other", begun.maxes) : texts("Ready.Maxes.None")}
        />
      </List>
      <ActionBar>
        <Button look="ghost" onClick={onHome}>
          {texts("Ready.Home")}
        </Button>
        <Button look="primary" icon="i-plus" onClick={onLog}>
          {texts("Ready.Log")}
        </Button>
      </ActionBar>
    </div>
  );
}
