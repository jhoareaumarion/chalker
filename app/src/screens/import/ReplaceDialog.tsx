import { Alert } from "../../components/Alert";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import type { Entries } from "../../site-copy/check";
import { eraseText, moment, texts } from "../../site-copy/words";

export interface ReplaceDialogProps {
  open: boolean;
  /** What was noted here and would go; null when there is nothing. */
  entries: Entries | null;
  /** When the last copy was made; null without one. */
  copiedAt: string | null;
  onClose: () => void;
  onConfirm: () => void;
}

/** Before a copy takes the place of what is on this phone (6b, 6c). */
export function ReplaceDialog({ open, entries, copiedAt, onClose, onConfirm }: ReplaceDialogProps) {
  if (!entries && copiedAt !== null) {
    return (
      <ConfirmDialog
        open={open}
        onClose={onClose}
        title={texts("Replace.Copy")}
        confirm={{ text: texts("Replace.Copy.Do"), onClick: onConfirm }}
      >
        <p>{texts("Replace.Copy.Note", moment(copiedAt))}</p>
      </ConfirmDialog>
    );
  }
  const erased = entries && eraseText(entries, copiedAt === null ? "Here" : "Since");
  return (
    <ConfirmDialog
      open={open}
      onClose={onClose}
      title={texts("Replace.Logbook")}
      confirm={{ text: texts("Replace.Logbook.Do"), look: "danger-solid", onClick: onConfirm }}
    >
      <p>{texts("Replace.Logbook.Note")}</p>
      {erased && (
        <Alert kind="warn" title={erased.title}>
          <p>{erased.note}</p>
        </Alert>
      )}
    </ConfirmDialog>
  );
}
