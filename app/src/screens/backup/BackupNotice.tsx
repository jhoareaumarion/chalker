import { backing } from "../../backup/automatically";
import type { BackupProblem } from "../../backup/phone";
import { isPaused, noticeText, texts } from "../../backup/words";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { focusTitle, open } from "../../navigation";
import { useStore } from "../../store";

/** What a pause waits for. */
const BUTTONS: Partial<Record<BackupProblem, "SignIn" | "NoKey.Type" | "Another" | "OtherPhone.See">> = {
  "signed-out": "SignIn",
  "no-key": "NoKey.Type",
  "other-account": "Another",
  "other-phone": "OtherPhone.See",
};

/** Too long without a backup, on Accueil (3c of sauvegarde-ecrans.html). Its page tells the rest. */
export function BackupNotice() {
  const warns = useStore(backing.warns);
  const state = useStore(backing);
  if (!warns || state.running) return null;
  const { title, note } = noticeText(state);
  const paused = isPaused(state.failed);
  return (
    <div className="alert alert-warn" role="status">
      <Icon name="i-warn" />
      <div className="alert-body row-main stack-sm">
        <p className="alert-title">{title}</p>
        <p>{note}</p>
        <div className="title-row">
          <Button
            small
            look="ghost"
            onClick={() => {
              backing.later();
              focusTitle(); // the button has gone
            }}
          >
            {texts("Later")}
          </Button>
          <Button
            small
            onClick={() => {
              if (!paused) void backing.now();
              open("/profile/backups");
            }}
          >
            {texts((state.failed && BUTTONS[state.failed]) ?? "Now")}
          </Button>
        </div>
      </div>
    </div>
  );
}
