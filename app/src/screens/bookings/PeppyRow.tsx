import { useState } from "react";
import { peppy } from "../../bookings/automatically";
import { AppIcon } from "../../components/AppIcon";
import { IconButton } from "../../components/IconButton";
import { Row } from "../../components/Row";
import { Tag } from "../../components/Tag";
import peppyLogo from "../../connections/logos/peppy.png";
import { useStore } from "../../store";
import { texts as apps } from "../apps/words";
import { DisconnectPeppy } from "./DisconnectPeppy";
import { readTime, texts } from "./words";

/** Peppy among the connected apps of Profil (1e of cours-peppy.html). */
export function PeppyRow() {
  const { reading, readAt } = useStore(peppy);
  const [leaving, setLeaving] = useState(false);
  const name = texts("Name");
  const note =
    reading === "refused" ? (
      <Tag look="warn">{texts("Row.Refused")}</Tag>
    ) : reading === "missing" ? (
      <Tag look="warn">{texts("Row.Missing")}</Tag>
    ) : readAt ? (
      texts("Row.Read", readTime(readAt))
    ) : (
      apps("State")
    );
  return (
    <>
      <Row
        href="#/profile/apps/peppy"
        start={<AppIcon src={peppyLogo} />}
        title={name}
        note={note}
        action={
          <IconButton
            icon="i-x"
            look="danger"
            name={apps("Disconnect.Name", name)}
            title={apps("Disconnect")}
            onClick={() => setLeaving(true)}
          />
        }
      />
      {leaving && <DisconnectPeppy onClose={() => setLeaving(false)} />}
    </>
  );
}
