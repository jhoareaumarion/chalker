import { page } from "../../page";
import { ReportScreen } from "./ReportScreen";

function Report() {
  return <ReportScreen />;
}

export default page("/report", Report);
