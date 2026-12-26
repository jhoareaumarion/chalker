import { page } from "../../page";
import { Trends } from "./Trends";

/** « Tendances » opened on a section, where a tile of « Forme » leads: /trends/nuits. */
export default page("/trends/:section", Trends);
