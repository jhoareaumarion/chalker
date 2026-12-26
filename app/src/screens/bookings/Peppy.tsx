import { useEffect, useState } from "react";
import { peppy } from "../../bookings/automatically";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { AppIcon } from "../../components/AppIcon";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import peppyLogo from "../../connections/logos/peppy.png";
import { useData } from "../../data/useData";
import { BACK, openInPlace } from "../../navigation";
import { distinctClasses } from "../../rules/bookings";
import type { Day } from "../../rules/days";
import type { Database } from "../../storage/database";
import { bookings } from "../../storage/tables";
import { useStore } from "../../store";
import { texts as apps } from "../apps/words";
import { CalendarLost } from "./CalendarLost";
import { DisconnectPeppy } from "./DisconnectPeppy";
import { Fact } from "./Fact";
import { comingText, readTime, texts } from "./words";

const readComing = async (data: Database, today: Day) => distinctClasses(await data.all(bookings), today);

/** The page of Peppy once it is connected (1d, 1g to 1i of cours-peppy.html). */
export function Peppy() {
  const { connected, reading, readAt } = useStore(peppy);
  const coming = useData(readComing, useToday());
  const [leaving, setLeaving] = useState(false);
  // Disconnected meanwhile, or never connected.
  useEffect(() => {
    if (connected === false) openInPlace((address) => address === "/profile/apps/peppy", "/profile");
  }, [connected]);
  if (!connected || !coming) return null;
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Name")} />
      <CalendarLost />
      {reading === "missing" && (
        <Alert kind="warn" role="status" title={texts("Missing")}>
          <p>{texts("Missing.Note")}</p>
        </Alert>
      )}
      {(reading === "read" || reading === null) && (
        <>
          <Card gap="sm">
            <div className="row">
              <AppIcon src={peppyLogo} />
              <span className="row-main">
                <span className="row-title">{apps("State")}</span>
                {readAt && (
                  <>
                    <br />
                    <span className="muted small num">{texts("Read", readTime(readAt))}</span>
                  </>
                )}
              </span>
            </div>
            <p>{comingText(coming)}</p>
          </Card>
          <ul className="card facts">
            <Fact icon="i-info" title={texts("Fact.Cancel")}>
              {texts("Fact.Cancel.Note")}
            </Fact>
          </ul>
        </>
      )}
      <Button look="danger" block icon="i-x" onClick={() => setLeaving(true)}>
        {apps("Disconnect.Name", texts("Name"))}
      </Button>
      {leaving && <DisconnectPeppy onClose={() => setLeaving(false)} />}
    </div>
  );
}
