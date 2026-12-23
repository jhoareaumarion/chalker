import { Stepper } from "../src/components/Stepper";
import type { Examples } from "./example";
import { Held } from "./Held";

const next = "the blocks of a session come in the next pull request";

export default {
  specimen: "app-components",
  leftOut: {
    "s-mv": next,
    "s-renfo-type": next,
    "s-type-tiles": next,
    "s-types": next,
    "s-session-link": next,
    "s-fold": next,
    "s-picker": next,
    "s-tiles": next,
    "s-review-tile": next,
    "s-todo": next,
    "s-forme": next,
    "s-progression": next,
    "s-goal": next,
    "s-mini": next,
    "s-netbar": next,
    "s-run": next,
    "s-rpe": next,
  },
  examples: [
    {
      section: "s-step",
      render: () => (
        <Held start="3">
          {(value, set) => (
            <Stepper
              label="Nombre de tours"
              less="Un tour de moins"
              more="Un tour de plus"
              min={1}
              max={99}
              unit="tours"
              hint="De 1 à 99."
              value={value}
              onChange={set}
            />
          )}
        </Held>
      ),
    },
  ],
} satisfies Examples;
