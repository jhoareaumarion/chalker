import { type ReactNode, useId, useRef } from "react";
import { componentTexts } from "../texts/texts";
import { Button, type ButtonProps } from "./Button";
import { ButtonRow } from "./ButtonRow";
import { Modal } from "./Modal";

export interface ConfirmDialogProps {
  open: boolean;
  /** « Annuler », Escape or a tap beside it: the screen sets `open` to false. */
  onClose: () => void;
  /** The question: « Supprimer cette séance ? ». */
  title: string;
  /** The id of what a screen reader says when it opens, after the title. */
  describedBy?: string;
  /** In place of « Annuler », when it says more: « Continuer la séance ». */
  stay?: string;
  /** What it does, and an error when it failed. */
  children: ReactNode;
  /** The button that does it: « Supprimer », "danger-solid", `i-trash`. */
  confirm: Pick<ButtonProps, "look" | "icon" | "disabled" | "busy" | "onClick"> & { text: string };
}

/** A question before something that cannot be taken back. Opens on « Annuler ». */
export function ConfirmDialog({ open, onClose, title, describedBy, stay, children, confirm }: ConfirmDialogProps) {
  const id = useId();
  const cancel = useRef<HTMLButtonElement>(null);
  const { text, ...button } = confirm;
  return (
    <Modal open={open} onClose={onClose} labelledBy={id} describedBy={describedBy} focus={cancel}>
      <h2 id={id}>{title}</h2>
      {children}
      <ButtonRow>
        <Button look="ghost" onClick={onClose} ref={cancel}>
          {stay ?? componentTexts("Cancel")}
        </Button>
        <Button {...button}>{text}</Button>
      </ButtonRow>
    </Modal>
  );
}
