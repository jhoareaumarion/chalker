import { type ReactNode, type RefObject, useEffect, useRef } from "react";
import { useBack } from "../navigation";
import { classes } from "./classes";

export interface ModalProps {
  open: boolean;
  /** Asked by Escape, the back button of the phone, a tap beside it or a link in it: the screen sets `open` to false. */
  onClose: () => void;
  /** The id of its title. */
  labelledBy: string;
  sheet?: boolean;
  /** The id of what a screen reader says after the title. */
  describedBy?: string | undefined;
  /** Takes the focus when it opens. */
  focus: RefObject<HTMLElement | null>;
  children: ReactNode;
}

/**
 * What ConfirmDialog and ActionSheet share: the native modal dialog, which keeps the focus inside. The focus goes back
 * to what opened it.
 */
export function Modal({ open, onClose, labelledBy, describedBy, sheet, focus, children }: ModalProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  useBack(open, onClose);
  useEffect(() => {
    const box = dialog.current;
    if (!open || !box) return;
    const opener = document.activeElement;
    box.showModal();
    focus.current?.focus();
    return () => {
      box.close();
      if (opener instanceof HTMLElement && opener.isConnected) opener.focus();
    };
  }, [open, focus]);
  return (
    // biome-ignore lint/a11y/useKeyWithClickEvents: the tap beside it; the browser has the key, Escape.
    <dialog
      ref={dialog}
      className={classes("dialog", sheet && "dialog-sheet", "stack")}
      aria-labelledby={labelledBy}
      aria-describedby={describedBy}
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      // The browser may close it without asking, the second time the back button is pressed.
      onClose={(event) => {
        if (open && !event.currentTarget.open) onClose();
      }}
      // The dialog itself is touched only beside its content, on the backdrop. A link leads to a page, which would come
      // back to an open dialog.
      onClick={(event) => {
        const { target } = event;
        if (target === event.currentTarget || (target instanceof Element && target.closest("a[href]"))) onClose();
      }}
    >
      {children}
    </dialog>
  );
}
