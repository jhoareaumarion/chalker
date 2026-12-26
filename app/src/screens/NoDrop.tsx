import { catalogues } from "../catalogues";
import { Alert } from "../components/Alert";
import { placeCatalogueFindArea } from "../rules/place-catalogue-rules";
import { texts } from "./bookings/words";

/** « Mezzanine : on ne lâche pas la barre. », where the area asks for it. No lift is refused (ADR 0072, section 6). */
export function NoDrop({ area: key }: { area: string | null }) {
  const area = placeCatalogueFindArea(catalogues.places, key);
  return area?.noDrop ? <Alert kind="warn">{texts("NoDrop", area.name)}</Alert> : null;
}
