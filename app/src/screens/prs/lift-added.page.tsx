import { Alert } from "../../components/Alert";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { page } from "../../page";
import type { Database } from "../../storage/database";
import liftAddFr from "../../texts/liftAdd.fr.json";
import { reader } from "../../texts/texts";
import { LiftScreen } from "./LiftScreen";

const texts = reader(liftAddFr);

const readName = async (data: Database, id: string) => (await allMovements(data)).get(id)?.name ?? null;

/** The page of a lift right after it is added (`?added=true` on the site). */
function LiftAdded({ id }: { id: string }) {
  const name = useData(readName, id);
  if (name === undefined) return null;
  return (
    <LiftScreen
      id={id}
      reps="1"
      notice={
        name && (
          <Alert kind="success" role="status">
            {texts("Added", name)}
          </Alert>
        )
      }
    />
  );
}

export default page("/lifts/:id/added", LiftAdded);
