import { EditingBand } from "../src/components/EditingBand";
import { List } from "../src/components/List";
import { LoadList } from "../src/components/LoadList";
import { MaxLoadField } from "../src/components/MaxLoadField";
import { MovementRow } from "../src/components/MovementRow";
import { PartCard } from "../src/components/PartCard";
import { type EditedSet, SetList } from "../src/components/SetList";
import type { Examples } from "./example";
import { Held } from "./Held";

const nothing = () => {};

export default {
  specimen: "editing",
  examples: [
    { section: "s-band", render: () => <EditingBand href="#s-band" /> },
    {
      section: "s-card",
      render: () => (
        <PartCard
          title="AMRAP 12′"
          level="h3"
          edit={{ href: "#s-card", name: "Modifier AMRAP 12′" }}
          menu={{
            name: "Actions de AMRAP 12′",
            actions: [
              { icon: "i-up", text: "Monter", onSelect: nothing },
              { icon: "i-down", text: "Descendre", onSelect: nothing },
              { icon: "i-trash", text: "Retirer", look: "danger", onSelect: nothing },
            ],
          }}
        >
          <p>15 Wall ball – 9 kg</p>
        </PartCard>
      ),
    },
    {
      section: "s-row",
      render: () => (
        <List ordered>
          <MovementRow
            href="#s-row"
            movement="Wall ball"
            summary="15 reps · 9 kg"
            onDown={nothing}
            onRemove={nothing}
          />
          <MovementRow href="#s-row" movement="Pull-up" summary="10 reps" onUp={nothing} onRemove={nothing} fresh />
        </List>
      ),
    },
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
    {
      section: "s-loads",
      render: () => (
        <div className="stack">
          <MaxLoadField label="Charge max" value="140" onChange={nothing} place={3} sets={4} onPlace={nothing} />
          <div className="stack-sm">
            <p className="label" id="loads-example">
              Charges des séries, en kg
            </p>
            <Held<readonly string[]> start={["", "120", "", "140"]}>
              {(loads, set) => (
                <LoadList
                  labelledBy="loads-example"
                  loads={loads}
                  top={3}
                  steps={[2.5, 5, 10]}
                  canAdd={(at) => at > 0}
                  onAdd={nothing}
                  onChange={(at, load) => set(loads.map((each, other) => (other === at ? load : each)))}
                  onLeave={nothing}
                />
              )}
            </Held>
          </div>
        </div>
      ),
    },
  ],
} satisfies Examples;
