import { useState } from "react";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { ErrorMessage } from "../../components/ErrorMessage";
import { open } from "../../navigation";
import { appSwitch } from "../../switch/switch";
import { texts } from "../../switch/words";

/** Before a new logbook takes the place of the copy that waits for the switch: the site keeps the logbook. */
export function GiveUpCopy({ onClose, onDone }: { onClose: () => void; onDone: () => void }) {
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState<"offline" | "unavailable" | null>(null);
  const giveUp = async () => {
    setBusy(true);
    setFailed(null);
    const end = await appSwitch.giveUp().catch(() => "unavailable" as const);
    setBusy(false);
    if (end === "offline" || end === "unavailable") return setFailed(end);
    onClose();
    // The site is no logbook any more: the page of the switch tells.
    if (end === "done") onDone();
    else open("/switch");
  };
  return (
    <ConfirmDialog
      open
      onClose={() => busy || onClose()}
      title={texts("GiveUp")}
      confirm={{ text: texts("GiveUp.Do"), look: "danger-solid", busy, onClick: () => void giveUp() }}
    >
      <p>{texts("GiveUp.Note")}</p>
      <div role="alert">{failed && <ErrorMessage id="give-up-error">{texts(`GiveUp.${failed}`)}</ErrorMessage>}</div>
    </ConfirmDialog>
  );
}
