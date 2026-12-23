import { movementKeyOf } from "../../src/rules/movement";
import { compareFrench, compareText, trim } from "../../src/rules/strings";
import { compare } from "../comparison/compare";

compare("texts", (input: { text: string } | { texts: string[] }) => {
  if ("text" in input) return { trimmed: trim(input.text), key: movementKeyOf(input.text) };
  const isIds = input.texts.every((text) => /^[0-9a-f-]{36}$/.test(text));
  return {
    ordinal: input.texts.toSorted(compareText),
    french: isIds ? null : input.texts.toSorted(compareFrench),
  };
});
