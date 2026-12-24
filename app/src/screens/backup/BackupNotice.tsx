import { backing } from "../../backup/automatically";
import { noticeText, texts } from "../../backup/words";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { focusTitle, open } from "../../navigation";
import { useStore } from "../../store";

/** Too long without a backup, on Accueil (3c of sauvegarde-ecrans.html). Its page tells the rest. */
export function BackupNotice() {
  const warns = useStore(backing.warns);
  const state = useStore(backing);
  if (!warns || state.running) return null;
  const { title, note } = noticeText(state);
  const paused = state.failed === "signed-out" || state.failed === "no-key";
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
            {texts(state.failed === "signed-out" ? "SignIn" : state.failed === "no-key" ? "NoKey.Type" : "Now")}
          </Button>
        </div>
      </div>
    </div>
  );
}
