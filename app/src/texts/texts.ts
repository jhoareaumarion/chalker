import commonFr from "./common.fr.json";
import componentsFr from "./components.fr.json";
import movementPickerFr from "./movementPicker.fr.json";
import skillsFr from "./skills.fr.json";
import trainingFr from "./training.fr.json";

// Every text of the interface is French and comes from a resource file, one per area (ADR 0009). A key that does not
// exist is a type error.

/** Reads the texts of one area. A text with slots, "{0} sur {1}", takes its values already formatted. */
export function reader<Key extends string>(resource: Record<Key, string>) {
  return (key: Key, ...slots: string[]): string =>
    resource[key].replace(/\{(\d+)\}/g, (_, index: string) => {
      const value = slots[Number(index)];
      if (value === undefined) throw new Error(`The text ${key} has no value for {${index}}`);
      return value;
    });
}

export const common = reader(commonFr);

/** The texts the components fix themselves, the same on every screen. */
export const componentTexts = reader(componentsFr);
export const movementPickerTexts = reader(movementPickerFr);
export const skillTexts = reader(skillsFr);
export const trainingTexts = reader(trainingFr);
