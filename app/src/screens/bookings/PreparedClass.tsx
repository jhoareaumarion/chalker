import { useId, useRef, useState } from "react";
import { notGoing } from "../../bookings/going";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { Modal } from "../../components/Modal";
import { openInPlace } from "../../navigation";
import type { Booking } from "../../rules/bookings";
import type { Session } from "../../rules/session";
import { database } from "../../storage/storage";
import { componentTexts } from "../../texts/texts";
import { sayNotGoing } from "./NotGoing";
import { classAt, texts, timesText } from "./words";

/** The class that a planned session was prepared for, on its page (5c and 3b of cours-peppy.html). */
export function PreparedClass({ booking, session }: { booking: Booking; session: Session }) {
  const [asking, setAsking] = useState(false);
  return (
    <div className="card stack-sm">
      <p>
        <strong>{booking.name}</strong>
      </p>
      <p className="muted small num">{texts("When", texts("Booked"), timesText(booking))}</p>
      <div className="title-row">
        <Button small name={texts("NotGoing.Name", booking.name)} onClick={() => setAsking(true)}>
          {texts("NotGoing")}
        </Button>
      </div>
      {asking && <KeepOrDelete booking={booking} session={session} onClose={() => setAsking(false)} />}
    </div>
  );
}

/** The app never deletes a session by itself: the athlete says what becomes of this one. */
function KeepOrDelete({ booking, session, onClose }: { booking: Booking; session: Session; onClose: () => void }) {
  const title = useId();
  const about = useId();
  const cancel = useRef<HTMLButtonElement>(null);
  const [busy, setBusy] = useState<"keep" | "delete" | null>(null);
  const [failed, setFailed] = useState(false);
  const isRenfo = session.plannedSkills.length + session.plannedLifts.length > 0 || onlyRenfo(session);
  const own = `/sessions/${session.id}`;
  const leave = async (what: "keep" | "delete") => {
    setBusy(what);
    setFailed(false);
    try {
      const ids = await notGoing(await database(), booking, what === "delete" ? session.id : null);
      onClose();
      if (what === "delete") openInPlace((address) => address.startsWith(own), "/sessions");
      sayNotGoing(ids);
    } catch {
      setBusy(null);
      setFailed(true);
    }
  };
  return (
    <Modal
      open
      onClose={() => {
        if (!busy) onClose();
      }}
      labelledBy={title}
      describedBy={about}
      focus={cancel}
    >
      <h2 id={title}>{texts("NotGoing.Ask")}</h2>
      {failed && (
        <Alert kind="error" role="alert" title={texts("NotGoing.Failed")}>
          <p>{texts("NotGoing.Failed.Note")}</p>
        </Alert>
      )}
      <p id={about}>{texts(isRenfo ? "NotGoing.Ask.Renfo" : "NotGoing.Ask.Session", classAt(booking))}</p>
      <p>{texts("NotGoing.Ask.Peppy")}</p>
      <ButtonRow>
        <Button look="ghost" onClick={onClose} disabled={busy !== null} ref={cancel}>
          {componentTexts("Cancel")}
        </Button>
        <Button busy={busy === "keep"} disabled={busy !== null} onClick={() => void leave("keep")}>
          {texts(isRenfo ? "NotGoing.Keep.Renfo" : "NotGoing.Keep.Session")}
        </Button>
        <Button
          look="danger-solid"
          icon="i-trash"
          busy={busy === "delete"}
          disabled={busy !== null}
          onClick={() => void leave("delete")}
        >
          {texts(isRenfo ? "NotGoing.Delete.Renfo" : "NotGoing.Delete.Session")}
        </Button>
      </ButtonRow>
    </Modal>
  );
}

const onlyRenfo = ({ parts }: Session) => {
  const work = parts.filter(({ type }) => type !== "rest");
  return work.length > 0 && work.every(({ type }) => type === "accessory");
};
