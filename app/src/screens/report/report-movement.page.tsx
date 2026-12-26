import { page } from "../../page";
import { ReportScreen } from "./ReportScreen";

/** The address holds the name, encoded: a slash of it would make two parts. */
function ReportMovement({ movement }: { movement: string }) {
  return <ReportScreen movement={decodeURIComponent(movement)} />;
}

export default page("/report/:movement", ReportMovement);
