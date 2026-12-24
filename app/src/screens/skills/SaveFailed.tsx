import { Alert } from "../../components/Alert";
import { common } from "../../texts/texts";

/** Above a form that could not be written. */
export function SaveFailed() {
  return (
    <Alert kind="error" role="alert" title={common("Page.Failed")}>
      <p>{common("Page.Failed.Note")}</p>
    </Alert>
  );
}
