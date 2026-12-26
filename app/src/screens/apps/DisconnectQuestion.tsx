import { useState } from "react";
import { Alert } from "../../components/Alert";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { focusTitle, openInPlace } from "../../navigation";
import { readings } from "../../readings/automatically";
import { say } from "../profile/notice";
import type { ConnectedApp } from "./apps";
import { brandText, brandWords, leftText, texts } from "./words";

/** « Déconnecter Polar ? », from the cross of Profil or the page of the app: both end on Profil, which says it (8 to 8c). */
export function DisconnectQuestion({ app: { brand, status }, onClose }: { app: ConnectedApp; onClose: () => void }) {
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const { name } = brandWords[brand];
  const leave = async () => {
    setBusy(true);
    setFailed(false);
    try {
      const withdrawal = await readings.leave(brand);
      onClose();
      openInPlace((address) => address.startsWith("/profile/apps"), "/profile");
      say({ page: "/profile", ...leftText(brand, withdrawal) });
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
      title={texts("Disconnect.Title", name)}
      confirm={{ text: texts("Disconnect"), look: "danger-solid", busy, onClick: () => void leave() }}
    >
      {failed && (
        <Alert kind="error" role="alert" title={texts("Disconnect.Failed", name)}>
          <p>{texts("Disconnect.Failed.Note")}</p>
        </Alert>
      )}
      <p>{brandText(brand, "Stops")}</p>
      {/* Without an access here, there is nothing that Chalker could withdraw. */}
      <p>{status === "again" ? texts("Disconnect.ByHand", name) : brandText(brand, "Access")}</p>
    </ConfirmDialog>
  );
}
