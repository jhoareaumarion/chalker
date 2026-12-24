import { page } from "../../page";
import { LiftScreen } from "./LiftScreen";

function Lift({ id }: { id: string }) {
  return <LiftScreen id={id} reps="1" />;
}

export default page("/lifts/:id", Lift);
