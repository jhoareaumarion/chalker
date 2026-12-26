import { peppy } from "../../bookings/automatically";
import { peppyPhone } from "../../bookings/phone";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { useStore } from "../../store";
import { texts } from "./words";

/** The permission was taken back since Peppy was connected, on Accueil and on its page (1h of cours-peppy.html). */
export function CalendarLost() {
  const { connected, reading } = useStore(peppy);
  if (!connected || reading !== "refused") return null;
  return (
    <div className="alert alert-warn" role="status">
      <Icon name="i-warn" />
      <div className="alert-body row-main stack-sm">
        <p className="alert-title">{texts("Lost")}</p>
        <p>{texts("Lost.Note")}</p>
        <div className="title-row">
          <Button small onClick={() => void peppyPhone.openSettings().catch(() => {})}>
            {texts("Settings")}
          </Button>
        </div>
      </div>
    </div>
  );
}
