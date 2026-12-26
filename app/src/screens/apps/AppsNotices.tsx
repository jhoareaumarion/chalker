import { backing } from "../../backup/automatically";
import { useToday } from "../../clock";
import { Button } from "../../components/Button";
import { classes } from "../../components/classes";
import { Icon } from "../../components/Icon";
import { focusTitle, open } from "../../navigation";
import { readings } from "../../readings/automatically";
import { isPutOff, putOff, putOffs } from "../../readings/put-off";
import { useStore } from "../../store";
import { useConnectedApps } from "./apps";
import { appsNotices } from "./notices";
import { texts } from "./words";

/** The apps that need the athlete, on Accueil. « Plus tard »: until the next day. */
export function AppsNotices() {
  const apps = useConnectedApps();
  const today = useToday();
  const backupsWarn = useStore(backing.warns);
  const { failed } = useStore(backing);
  useStore(putOffs);
  if (!apps) return null;
  return appsNotices(apps, today, backupsWarn && failed === "signed-out")
    .filter(({ brands }) => !brands.every((brand) => isPutOff(brand, today)))
    .map(({ brands, kind, icon, title, note, button, buttonName, opens }) => (
      <div key={title} className={classes("alert", kind === "warn" && "alert-warn")} role="status">
        <Icon name={icon} />
        <div className="alert-body row-main stack-sm">
          <p className="alert-title">{title}</p>
          <p>{note}</p>
          <div className="title-row">
            <Button
              small
              look="ghost"
              onClick={() => {
                putOff(today, ...brands);
                focusTitle(); // the button has gone
              }}
            >
              {texts("Home.Later")}
            </Button>
            <Button
              small
              {...(buttonName && { name: buttonName })}
              onClick={() => {
                if (opens) open(opens);
                else for (const brand of brands) void readings.now(brand).catch(() => {});
              }}
            >
              {button}
            </Button>
          </div>
        </div>
      </div>
    ));
}
