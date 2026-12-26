import { useState } from "react";
import { peppy } from "../../bookings/automatically";
import { Alert } from "../../components/Alert";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { focusTitle, openInPlace } from "../../navigation";
import { texts as apps } from "../apps/words";
import { say } from "../profile/notice";
import { texts } from "./words";

/** « Déconnecter Peppy ? », from the cross of Profil or its page (1i of cours-peppy.html). */
export function DisconnectPeppy({ onClose }: { onClose: () => void }) {
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const name = texts("Name");
  const leave = async () => {
    setBusy(true);
    setFailed(false);
    try {
      await peppy.disconnect();
      onClose();
      openInPlace((address) => address.startsWith("/profile/apps"), "/profile");
      say({ page: "/profile", title: apps("Left.Title", name), text: texts("Left") });
      requestAnimationFrame(focusTitle); // the row that asked has gone
    } catch {
      setBusy(false);
      setFailed(true);
    }
  };
  return (
    <ConfirmDialog
      open
      onClose={() => {
        if (!busy) onClose();
      }}
      title={apps("Disconnect.Title", name)}
      confirm={{ text: apps("Disconnect"), look: "danger-solid", busy, onClick: () => void leave() }}
    >
      {failed && (
        <Alert kind="error" role="alert" title={apps("Disconnect.Failed", name)}>
          <p>{apps("Disconnect.Failed.Note")}</p>
        </Alert>
      )}
      <p>{texts("Disconnect.Text")}</p>
    </ConfirmDialog>
  );
}
