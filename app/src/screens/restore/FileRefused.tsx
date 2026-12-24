import { Alert } from "../../components/Alert";
import type { FileProblem } from "../../files/source";
import { texts } from "../../restore/words";

/** Why the file that was chosen is not restored (6d of sauvegarde-ecrans.html). */
export const FileRefused = ({ problem }: { problem: FileProblem }) => (
  <Alert kind="error" role="alert" title={texts(problem === "not-a-backup" ? "NotBackup" : "NotRead")}>
    <p>{texts(problem === "not-a-backup" ? "NotBackup.Note" : "NotRead.Note")}</p>
  </Alert>
);
