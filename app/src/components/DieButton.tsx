import { useLayoutEffect, useRef } from "react";
import { Icon } from "./Icon";

export interface DieButtonProps {
  /** What it does, for a screen reader: « Changer au hasard le mouvement DB Row ». */
  name: string;
  /** « Au hasard ». */
  title: string;
  onRoll: () => void;
  /** How many times it gave another movement: the die turns each time. */
  rolls?: number;
}

/** Draws another movement, in the corner of an item of a list, beside its ActionMenu. */
export function DieButton({ name, title, onRoll, rolls = 0 }: DieButtonProps) {
  const button = useRef<HTMLButtonElement>(null);
  useLayoutEffect(() => {
    if (rolls === 0 || !button.current) return;
    button.current.classList.remove("die-rolled");
    void button.current.offsetWidth; // the animation starts again
    button.current.classList.add("die-rolled");
  }, [rolls]);
  return (
    <button ref={button} type="button" className="btn btn-icon die" aria-label={name} title={title} onClick={onRoll}>
      <Icon name="i-die" />
    </button>
  );
}
