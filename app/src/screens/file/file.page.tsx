import { useEffect, useState } from "react";
import { texts as backupTexts } from "../../backup/words";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { Row } from "../../components/Row";
import { chooseBackupFile, copies } from "../../files/files";
import { logbookFile } from "../../files/phone";
import { chosenFile, type FileProblem } from "../../files/source";
import { texts } from "../../files/words";
import { BACK, open } from "../../navigation";
import { page } from "../../page";
import { useStore } from "../../store";
import { FileRefused } from "../restore/FileRefused";

/** « Copie dans un fichier », from Profil (7 to 7d of sauvegarde-ecrans.html). */
function FileCopyPage() {
  const state = useStore(copies);
  const [asking, setAsking] = useState(false);
  const [refused, setRefused] = useState<FileProblem | null>(null);
  useEffect(() => copies.seen, []);
  const busy = state.at === "saving" ? state.kind : null;

  const saveProtected = async () => {
    setRefused(null);
    // Without an answer, the save itself says that it failed.
    const key = await logbookFile.key().catch(() => null);
    if (key?.lost) open("/profile/backups/key");
    else if (key && !key.kept) open("/profile/file/key");
    else void copies.save("protected");
  };
  const restore = async () => {
    setRefused(null);
    copies.seen();
    const chosen = await chooseBackupFile();
    if (typeof chosen === "string") return setRefused(chosen);
    if (!chosen) return;
    chosenFile.set(chosen);
    open("/restore");
  };

  return (
    <div className="stack">
      <div className="stack-sm">
        <BackTitle href={BACK} title={backupTexts("File")} />
        <p>{texts("Where")}</p>
      </div>
      {state.at === "saved" && (
        <Alert kind="success" role="status" title={texts("Saved")}>
          <p>{texts(`Saved.${state.kind}`, state.name)}</p>
        </Alert>
      )}
      {state.at === "failed" && (
        <Alert kind="error" role="alert" title={texts("NotSaved")}>
          <p>{texts("NotSaved.Note")}</p>
        </Alert>
      )}
      {refused && <FileRefused problem={refused} />}
      <List>
        <Row
          start={<Icon name="i-lock" />}
          title={texts("Protected")}
          note={texts("Protected.Note")}
          busy={busy === "protected"}
          onClick={() => void saveProtected()}
        />
        <Row
          start={<Icon name="i-list" />}
          title={texts("Readable")}
          note={texts("Readable.Note")}
          busy={busy === "readable"}
          onClick={() => {
            setRefused(null);
            setAsking(true);
          }}
        />
      </List>
      <List>
        <Row
          start={<Icon name="i-copy" />}
          title={texts("Restore")}
          note={texts("Restore.Note")}
          onClick={() => void restore()}
        />
      </List>
      <ConfirmDialog
        open={asking}
        onClose={() => setAsking(false)}
        title={texts("Ask")}
        confirm={{
          text: texts("Ask.Do"),
          look: "primary",
          onClick: () => {
            setAsking(false);
            void copies.save("readable");
          },
        }}
      >
        <Alert kind="warn" title={texts("Ask.Title")}>
          <p>{texts("Ask.Note")}</p>
          <p>{texts("Ask.NoRestore")}</p>
        </Alert>
      </ConfirmDialog>
    </div>
  );
}

export default page("/profile/file", FileCopyPage);
