import { describe, expect, it } from "vitest";
import { cases, read } from "./cases";

// Runs the rules of the app on the cases that the C# rules wrote (comparison/), and expects the same results.
// How to add a subject: docs/how-to/port-a-rule-to-the-app.md.

export { inputs, read, subjects } from "./cases";

/**
 * One test per case of a subject: `rule` receives the input and gives what the C# gave. Everything must be the same,
 * `null` included. `approximate` names the only properties of the results whose numbers may differ, by TOLERANCE.
 */
export function compare<Input>(
  subject: string,
  rule: (input: Input) => unknown,
  { approximate = [] }: { approximate?: readonly string[] } = {},
) {
  describe(`${subject}, as the C#`, () => {
    for (const { name, input, expected } of cases(subject)) {
      it(name, () => {
        expect(rule(read(input) as Input)).toStrictEqual(read(expected, approximate));
      });
    }
  });
}
