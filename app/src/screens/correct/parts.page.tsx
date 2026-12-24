import { page } from "../../page";
import { Correct } from "./Correct";

/** « Modifier » on a plan whose day has come opens its parts; « Valider », its date and its score. */
function CorrectParts({ id }: { id: string }) {
  return <Correct id={id} parts />;
}

export default page("/sessions/:id/edit/parts", CorrectParts);
