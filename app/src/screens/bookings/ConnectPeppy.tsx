import { useEffect, useEffectEvent, useRef, useState } from "react";
import { peppy } from "../../bookings/automatically";
import type { PeppyEnd } from "../../bookings/peppy";
import { peppyPhone } from "../../bookings/phone";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { BulletList } from "../../components/BulletList";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { BACK, focusTitle, openInPlace } from "../../navigation";
import { texts as apps } from "../apps/words";
import { PrivacyLink } from "../profile/Privacy";
import { Fact } from "./Fact";
import { texts } from "./words";

/** What Chalker takes from the calendar and what it cannot know, before Android asks (1b and 1c of cours-peppy.html). */
export function ConnectPeppy() {
  const [end, setEnd] = useState<PeppyEnd | null>(null);
  const [busy, setBusy] = useState(false);
  /** The settings of Android were opened from here: the permission may be there on the way back. */
  const inSettings = useRef(false);
  const go = async () => {
    setBusy(true);
    const now = await peppy.connect();
    if (now === "connected")
      return openInPlace((address) => address.startsWith("/profile/apps"), "/profile/apps/peppy");
    setBusy(false);
    setEnd(now);
    scrollTo(0, 0);
    requestAnimationFrame(focusTitle);
  };
  const returned = useEffectEvent(() => {
    if (document.visibilityState !== "visible" || !inSettings.current) return;
    inSettings.current = false;
    void go();
  });
  useEffect(() => {
    const listener = () => returned();
    document.addEventListener("visibilitychange", listener);
    return () => document.removeEventListener("visibilitychange", listener);
  }, []);
  const settings = () => {
    inSettings.current = true;
    void peppyPhone.openSettings().catch(() => setEnd("failed"));
  };
  return (
    <div className="stack">
      <BackTitle href={BACK} title={apps("Connect.Title", texts("Name"))} />
      {end && end !== "connected" && (
        <Alert kind="error" icon="i-x" role="alert" title={texts("Refused")}>
          <p>{texts(end === "failed" ? "Failed.Note" : "Refused.Note")}</p>
        </Alert>
      )}
      <Card gap="sm">
        <p>{texts("Receives")}</p>
        <BulletList>
          <li>{texts("Receives.1")}</li>
        </BulletList>
      </Card>
      <ul className="card facts">
        <Fact icon="i-lock" title={texts("Fact.Only")}>
          {texts("Fact.Only.Note")}
        </Fact>
        <Fact icon="i-sessions" title={texts("Fact.Before")}>
          {texts("Fact.Before.Note")}
        </Fact>
        <Fact icon="i-info" title={texts("Fact.Cancel")}>
          {texts("Fact.Cancel.Note")}
        </Fact>
      </ul>
      <PrivacyLink />
      <ActionBar>
        {end === "blocked" ? (
          <Button look="primary" busy={busy} onClick={settings}>
            {texts("Android")}
          </Button>
        ) : (
          <Button look="primary" busy={busy} onClick={() => void go()}>
            {texts("Continue")}
          </Button>
        )}
      </ActionBar>
    </div>
  );
}
