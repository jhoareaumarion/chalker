import { page } from "../../page";
import { NewRecord } from "./NewRecord";

function RecordOfLift({ lift }: { lift: string }) {
  return <NewRecord lift={lift} />;
}

export default page("/prs/new/:lift", RecordOfLift);
