import { useState } from "react";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { page } from "../../page";
import { reminderState, testReminders, turnRemindersOff, turnRemindersOn } from "../../reminders/reminders";
import { texts } from "../../reminders/texts";
import { useStore } from "../../store";
import { SettingsTitle } from "./SettingsForm";

const SAID = { on: "Push.On", off: "Push.Off", denied: "Push.Denied" } as const;

/** Profile/Notifications.cshtml: the reminders of this phone. */
function Notifications() {
  const state = useStore(reminderState);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const [tested, setTested] = useState<"Sent" | "Failed" | null>(null);
  const change = async (does: () => Promise<unknown>) => {
    setBusy(true);
    setFailed(false);
    setTested(null);
    await does().catch(() => setFailed(true));
    setBusy(false);
  };
  const test = () =>
    change(() =>
      testReminders().then(
        () => setTested("Sent"),
        () => setTested("Failed"),
      ),
    );
  return (
    <div className="stack-lg">
      <SettingsTitle title={texts("Push.Title")} />
      {tested && (
        <Alert kind={tested === "Sent" ? "success" : "warn"} role="status">
          {texts(`Push.Tested.${tested}`)}
        </Alert>
      )}
      {state && (
        <>
          <div role="status">
            <p>{texts(failed ? "Push.Failed" : SAID[state])}</p>
          </div>
          <div className="stack-sm">
            {state === "on" && (
              <>
                <Button block busy={busy} onClick={() => void test()}>
                  {texts("Push.Test")}
                </Button>
                <Button block busy={busy} onClick={() => void change(turnRemindersOff)}>
                  {texts("Push.TurnOff")}
                </Button>
              </>
            )}
            {state === "off" && (
              <Button look="primary" block busy={busy} onClick={() => void change(turnRemindersOn)}>
                {texts("Push.TurnOn")}
              </Button>
            )}
          </div>
        </>
      )}
    </div>
  );
}

export default page("/profile/notifications", Notifications);
