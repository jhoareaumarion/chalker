import { type ReactNode, useId } from "react";
import { EquipmentPictogram } from "./EquipmentPictogram";

export interface GearBarProps {
  /** « 1 × Barre 20 kg ». */
  name: string;
  /** « Changer de barre ». */
  change: string;
  open: boolean;
  onOpen: (open: boolean) => void;
  /** « Quelle barre utilises-tu ? ». */
  question: string;
  /** The bars to choose from: Segments. */
  children: ReactNode;
}

/** The bar of a session, with the way to take another one. */
export function GearBar({ name, change, open, onOpen, question, children }: GearBarProps) {
  const id = useId();
  return (
    <div className="gear gear-bar">
      <EquipmentPictogram equipment="barbell" />
      <span className="gear-name num">{name}</span>
      <button
        type="button"
        className="btn btn-sm"
        aria-expanded={open}
        aria-controls={id}
        onClick={() => onOpen(!open)}
      >
        {change}
      </button>
      <fieldset id={id} hidden={!open}>
        <legend className="eyebrow">{question}</legend>
        {children}
      </fieldset>
    </div>
  );
}
