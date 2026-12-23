import { useId, useRef } from "react";
import { componentTexts } from "../texts/texts";
import { Button } from "./Button";
import { ButtonRow } from "./ButtonRow";
import { Icon, type IconName } from "./Icon";
import { List } from "./List";
import { Modal } from "./Modal";
import { Row } from "./Row";

export interface ActionSheetProps {
  open: boolean;
  /** « Annuler », Escape or a tap beside it: the screen sets `open` to false. */
  onClose: () => void;
  /** « Prévoir ». */
  title: string;
  choices: readonly { href: string; icon: IconName; title: string; note: string }[];
}

/** One button for a few pages of the same kind: they are listed at the bottom of the screen. */
export function ActionSheet({ open, onClose, title, choices }: ActionSheetProps) {
  const id = useId();
  const first = useRef<HTMLAnchorElement>(null);
  return (
    <Modal open={open} onClose={onClose} labelledBy={id} sheet focus={first}>
      <h2 id={id}>{title}</h2>
      <List>
        {choices.map((choice, at) => (
          <Row
            key={choice.href}
            href={choice.href}
            start={<Icon name={choice.icon} />}
            title={choice.title}
            note={choice.note}
            linkRef={at === 0 ? first : undefined}
          />
        ))}
      </List>
      <ButtonRow>
        <Button look="ghost" onClick={onClose}>
          {componentTexts("Cancel")}
        </Button>
      </ButtonRow>
    </Modal>
  );
}
