import type { ReactElement } from "react";
import { ActionMenu, type MenuAction } from "../../../components/ActionMenu";
import { classes } from "../../../components/classes";
import { FigurePictogram } from "../../../components/FigurePictogram";
import { StepLink } from "../StepLink";
import { texts } from "../source";

/** What the « … » of a line or of a part does: up, down, remove. */
export function movesOf(
  at: number,
  count: number,
  move: (by: -1 | 1) => void,
  remove: () => void,
): readonly MenuAction[] {
  return [
    { text: texts("Part.Up.Short"), icon: "i-up", disabled: at === 0, onSelect: () => move(-1) },
    { text: texts("Part.Down.Short"), icon: "i-down", disabled: at === count - 1, onSelect: () => move(1) },
    { text: texts("Part.Remove.Short"), icon: "i-trash", look: "danger", onSelect: remove },
  ];
}

export interface LineItemProps {
  title: string;
  /** « 15 reps · 9 kg ». */
  note: string;
  /** The movement whose figure is before the title. */
  figure?: string;
  onOpen: () => void;
  actions: readonly MenuAction[];
  /** A DieButton, for a movement that was proposed. */
  die?: ReactElement | undefined;
}

/** A movement, or sets, already entered: a tap changes it, its menu moves or removes it. */
export function LineItem({ title, note, figure, onOpen, actions, die }: LineItemProps) {
  return (
    <li className={classes("mv-item", die !== undefined && "has-die")}>
      <StepLink
        className="row mv-head"
        onOpen={() => {
          onOpen();
        }}
      >
        {figure !== undefined && <FigurePictogram movement={figure} />}
        <span className="mv-title">
          <span className="row-title">{title}</span> <span className="mv-sum num">{note}</span>
        </span>
      </StepLink>
      {die}
      <ActionMenu name={texts("Movements.Actions", title)} actions={actions} />
    </li>
  );
}
