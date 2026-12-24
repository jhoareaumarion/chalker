import { texts } from "../../backup/words";
import { restart } from "../../navigation";
import { page } from "../../page";
import { TurnOn } from "./TurnOn";

/** From Profil. Its end is the page of the backups, where the first one is being made. */
const TurnOnPage = () => (
  <TurnOn
    without={texts("Cancel")}
    onWithout={() => restart("/", "/profile")}
    onTurnedOn={() => restart("/", "/profile", "/profile/backups")}
  />
);

export default page("/profile/backups/on", TurnOnPage, { alone: true });
