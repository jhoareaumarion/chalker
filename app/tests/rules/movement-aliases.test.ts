import { expect, it } from "vitest";
import { movementAliasesParse } from "../../src/rules/movement-aliases";
import { InvalidCatalogueError } from "../../src/rules/seed-file";

// MovementAliases is a class of Chalker.Web, which the comparison does not reference: its checks are tested here.

const names = new Set(["Pull-up", "Push-up"]);
const parse = (...aliases: object[]) => movementAliasesParse(JSON.stringify({ aliases }), names);

const errorsOf = (run: () => unknown) => {
  try {
    run();
  } catch (problem) {
    if (problem instanceof InvalidCatalogueError) return problem.errors;
    throw problem;
  }
  return [];
};

it("an alias is found by what a search compares", () => {
  const { byKey, ambiguous } = parse(
    { alias: " Tractions Sautées-x ", movement: "Pull-up" },
    { alias: "PU", movements: ["Pull-up", "Push-up"], context: { "Pull-up": ["barre"] } },
    { alias: "one meaning", movements: ["Push-up"] },
  );
  expect([...byKey]).toStrictEqual([["tractionssauteesx", "Pull-up"]]);
  expect([...ambiguous]).toStrictEqual([
    ["pu", { movements: ["Pull-up", "Push-up"], context: { "Pull-up": ["barre"] } }],
  ]);
});

it("a wrong file is refused", () => {
  expect(errorsOf(() => parse({ alias: "a" }))).toStrictEqual(["'a': an alias has either one movement or several."]);
  expect(errorsOf(() => parse({ alias: "a", movement: "Pull-up", movements: ["Push-up"] }))).toStrictEqual([
    "'a': an alias has either one movement or several.",
  ]);
  expect(
    errorsOf(() => parse({ alias: "Développé", movement: "Pull-up" }, { alias: "developpe", movement: "Push-up" })),
  ).toStrictEqual(["'developpe': the alias is listed twice."]);
  const both = { alias: "pu", movements: ["Pull-up", "Push-up"] };
  expect(errorsOf(() => parse(both, both))).toStrictEqual(["'pu': the alias is listed twice."]);
  expect(errorsOf(() => parse(both, { alias: "p-u", movement: "Pull-up" }))).toStrictEqual([
    "'pu': the name has both one movement and several.",
  ]);
  expect(errorsOf(() => parse({ alias: "a", movement: "pull-up" }))).toStrictEqual([
    "'a': unknown movement 'pull-up'.",
  ]);
  expect(errorsOf(() => parse({ alias: "a", movements: ["Pull-up", "Sled"] }))).toStrictEqual([
    "'a': unknown movement 'Sled'.",
  ]);
  expect(() => parse({ alias: "a", movement: "Pull-up", other: 1 })).toThrow(InvalidCatalogueError);
  expect(() => movementAliasesParse("{", names)).toThrow("The alias catalogue is invalid:\nThe file is not valid:");
  expect(() => movementAliasesParse("null", names)).toThrow(InvalidCatalogueError);
});
