import { EditingBand } from "../src/components/EditingBand";
import { type EditedSet, SetList } from "../src/components/SetList";
import type { Examples } from "./example";
import { Held } from "./Held";

const next = "the blocks of a session come in the next pull request";

export default {
  specimen: "editing",
  leftOut: { "s-card": next, "s-row": next },
  examples: [
    { section: "s-band", render: () => <EditingBand href="#s-band" /> },
    {
      section: "s-set",
      render: () => (
        <Held<EditedSet[]>
          start={[{ values: ["10", "20"], warmup: true }, { values: ["8", "40"] }, { values: ["12", "42,5"] }]}
        >
          {(sets, set) => (
            <SetList columns={[{ unit: "reps" }, { unit: "kg" }]} sets={sets} onChange={set} warmup most={20} />
          )}
        </Held>
      ),
    },
    {
      section: "s-set",
      demo: 1,
      render: () => (
        <Held<EditedSet[]> start={[{ values: ["12", "17,5"] }, { values: ["12", "17,5"] }]}>
          {(sets, set) => (
            <SetList
              columns={[{ unit: "reps" }, { unit: "kg", choices: ["15", "17,5", "20"] }]}
              sets={sets}
              onChange={set}
              most={20}
            />
          )}
        </Held>
      ),
    },
  ],
} satisfies Examples;
