import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { SectionHead } from "../../components/SectionHead";
import { reminderState } from "../../reminders/reminders";
import { texts } from "../../reminders/texts";
import { useStore } from "../../store";

const ROW = { on: "Push.Row.On", off: "Push.Row.Off", denied: "Push.Row.Denied" } as const;

/** « Cet appareil » of Index.cshtml: not there where the phone cannot notify. */
export function DeviceSection() {
  const state = useStore(reminderState);
  if (state === null) return null;
  return (
    <section className="stack-sm" aria-labelledby="h-device">
      <SectionHead id="h-device" title={texts("Device.Title")} />
      <List>
        <Row href="#/profile/notifications" title={texts("Push.Title")} note={texts(ROW[state])} />
      </List>
    </section>
  );
}
