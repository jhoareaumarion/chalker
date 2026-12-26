import { useId, useRef } from "react";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { ConfirmDialog } from "../../components/ConfirmDialog";
import { Modal } from "../../components/Modal";
import type { Erased } from "../../site-copy/check";
import { importText, moment, texts } from "../../site-copy/words";

export interface ReplaceDialogProps {
  open: boolean;
  /** What was noted here and would go; null when there is nothing. */
  erased: Erased | null;
  /** When the last copy was made; null without one. */
  copiedAt: string | null;
  onClose: () => void;
  onConfirm: () => void;
}

/** Before a copy takes the place of what is on this phone (6b, 6c). */
export function ReplaceDialog({ open, erased, copiedAt, onClose, onConfirm }: ReplaceDialogProps) {
  if (erased?.run) return <RunFirst open={open} onClose={onClose} />;
  if (!erased && copiedAt !== null) {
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
  const goes = erased && importText(erased, copiedAt === null ? "Here" : "Since");
  return (
    <ConfirmDialog
      open={open}
      onClose={onClose}
      title={texts("Replace.Logbook")}
      confirm={{ text: texts("Replace.Logbook.Do"), look: "danger-solid", onClick: onConfirm }}
    >
      <p>{texts("Replace.Logbook.Note")}</p>
      {goes && (
        <Alert kind="warn" title={goes.title}>
          <p>{goes.note}</p>
        </Alert>
      )}
    </ConfirmDialog>
  );
}

/** A session is half done: nothing is imported over its progress. */
function RunFirst({ open, onClose }: Pick<ReplaceDialogProps, "open" | "onClose">) {
  const id = useId();
  const close = useRef<HTMLButtonElement>(null);
  return (
    <Modal open={open} onClose={onClose} labelledBy={id} focus={close}>
      <h2 id={id}>{texts("Run")}</h2>
      <p>{texts("Run.Note")}</p>
      <ButtonRow>
        <Button look="primary" onClick={onClose} ref={close}>
          {texts("Close")}
        </Button>
      </ButtonRow>
    </Modal>
  );
}
