import { Button } from "../../components/Button";
import { RunTitle } from "./RunTitle";
import { texts } from "./words";

export interface RunNotificationsProps {
  onAsk: () => void;
  onWithout: () => void;
  onQuit: () => void;
}

/** Why the notifications, before Android asks: it takes a second « no » as final (#1121, 1a). */
export function RunNotifications({ onAsk, onWithout, onQuit }: RunNotificationsProps) {
  return (
    <section className="stack">
      <RunTitle onQuit={onQuit}>{texts("Run.Notify.Title")}</RunTitle>
      <p>{texts("Run.Notify.Text")}</p>
      <p>{texts("Run.Notify.Without")}</p>
      <div className="actionbar actionbar-run">
        <Button look="primary" block onClick={onAsk}>
          {texts("Run.Notify.Ask")}
        </Button>
        <Button look="ghost" onClick={onWithout}>
          {texts("Run.Notify.GoWithout")}
        </Button>
      </div>
    </section>
  );
}
