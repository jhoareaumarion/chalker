import { readFileSync } from "node:fs";
import { expect, it } from "vitest";
import { iconNames } from "../../src/components/Icon";

it("knows every icon of the design system, and no other", () => {
  const sprite = readFileSync(
    new URL("../../../docs/ui-design/design-system/assets/icons.svg", import.meta.url),
    "utf8",
  );
  const drawn = [...sprite.matchAll(/<symbol id="([^"]+)"/g)].map(([, id]) => id);

  expect([...iconNames].sort()).toEqual(drawn.sort());
});
