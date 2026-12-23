import { type ComponentType, useRef, useState } from "react";
import { ActionMenu } from "../src/components/ActionMenu";
import { ActionSheet } from "../src/components/ActionSheet";
import { AnchorBar } from "../src/components/AnchorBar";
import { Button } from "../src/components/Button";
import { Computed } from "../src/components/Computed";
import { ConfirmDialog } from "../src/components/ConfirmDialog";
import { DurationWheel } from "../src/components/DurationWheel";
import { ErrorSummary } from "../src/components/ErrorSummary";
import { Field } from "../src/components/Field";
import { LevelSlider } from "../src/components/LevelSlider";
import { MovementPicker } from "../src/components/MovementPicker";
import { MovementReplacer } from "../src/components/MovementReplacer";
import type { MovementGroup } from "../src/components/MovementSearch";
import { NumberInput } from "../src/components/NumberInput";
import { OptionalMeasure } from "../src/components/OptionalMeasure";
import { PartTabs } from "../src/components/PartTabs";
import { SegmentedChoice } from "../src/components/SegmentedChoice";
import { type EditedSet, SetList } from "../src/components/SetList";
import { Stepper } from "../src/components/Stepper";
import { TimeField } from "../src/components/TimeField";
import { Wheel } from "../src/components/Wheel";
import { WheelColumn } from "../src/components/WheelColumn";

// Controls at work, each held by a small screen: what the tests of the keyboard and the focus use. « Résultat » says
// what the screen was given.

function Result({ children }: { children: string }) {
  return <Computed label="Résultat">{children}</Computed>;
}

function Confirm() {
  const [open, setOpen] = useState(false);
  const [done, setDone] = useState("rien");
  return (
    <>
      <Button look="danger" onClick={() => setOpen(true)}>
        Supprimer la séance
      </Button>
      <Result>{done}</Result>
      <ConfirmDialog
        open={open}
        onClose={() => setOpen(false)}
        title="Supprimer cette séance ?"
        confirm={{
          text: "Supprimer",
          look: "danger-solid",
          onClick: () => {
            setDone("supprimée");
            setOpen(false);
          },
        }}
      >
        <p>La suppression est définitive.</p>
      </ConfirmDialog>
    </>
  );
}

function Sheet() {
  const [open, setOpen] = useState(false);
  return (
    <>
      <Button onClick={() => setOpen(true)}>Prévoir</Button>
      <ActionSheet
        open={open}
        onClose={() => setOpen(false)}
        title="Prévoir une séance"
        choices={[
          { href: "#scene/sheet?pr", icon: "i-trophy", title: "Séance PR", note: "Tenter un record." },
          { href: "#scene/sheet?renfo", icon: "i-dumbbell", title: "Renfo", note: "Le lift, lourd." },
        ]}
      />
    </>
  );
}

function Menu() {
  const [done, setDone] = useState("rien");
  return (
    <>
      <div className="card card-link">
        <p>Row</p>
        <ActionMenu
          name="Actions pour Row"
          actions={[
            { text: "Monter", icon: "i-up", onSelect: () => setDone("monté"), disabled: true },
            { text: "Descendre", icon: "i-down", onSelect: () => setDone("descendu") },
            { text: "Retirer", icon: "i-trash", look: "danger", onSelect: () => setDone("retiré") },
          ]}
        />
      </div>
      <Result>{done}</Result>
    </>
  );
}

function Duration() {
  const [seconds, setSeconds] = useState(90);
  const options = [60, 90, 120].map((value) => ({ value: String(value), text: `${value} s` }));
  return (
    <>
      <SegmentedChoice
        label="Durées usuelles"
        look="tiles-4"
        options={options}
        value={String(seconds)}
        onChange={(value) => setSeconds(Number(value))}
      />
      <DurationWheel
        name="Durée"
        minutesName="Durée : minutes"
        secondsName="Durée : secondes"
        value={seconds}
        onChange={setSeconds}
        least={10}
        most={600}
      />
      <Result>{String(seconds)}</Result>
    </>
  );
}

const kilos = (value: number) => value.toFixed(1).replace(".", ",");

function Measure() {
  const [weight, setWeight] = useState<number | null>(null);
  const [open, setOpen] = useState(false);
  return (
    <OptionalMeasure
      label="Poids"
      value={weight === null ? null : `${kilos(weight)} kg`}
      open={open}
      onOpen={(opened) => {
        setOpen(opened);
        if (opened) setWeight(weight ?? 70);
      }}
      onRemove={() => {
        setWeight(null);
        setOpen(false);
      }}
    >
      <Wheel name="Poids">
        <WheelColumn
          name="Poids : kilos"
          value={weight ?? 70}
          onChange={setWeight}
          least={30}
          most={200}
          by={0.1}
          unit="kg"
          written={kilos}
          spoken={(value) => `${kilos(value)} kilos`}
        />
      </Wheel>
    </OptionalMeasure>
  );
}

function Time() {
  const [time, setTime] = useState("");
  return (
    <>
      <TimeField label="Temps" hint="Tape les chiffres à la suite." value={time} onChange={setTime} />
      <Result>{time || "vide"}</Result>
    </>
  );
}

function Rounds() {
  const [rounds, setRounds] = useState("2");
  return (
    <Stepper
      label="Nombre de tours"
      less="Un tour de moins"
      more="Un tour de plus"
      min={1}
      max={4}
      value={rounds}
      onChange={setRounds}
      unit="tours"
      hint="De 1 à 4."
    />
  );
}

function Sets() {
  const [sets, setSets] = useState<EditedSet[]>([{ values: ["10", "60"] }, { values: ["8", "70"] }]);
  return (
    <>
      <SetList columns={[{ unit: "reps" }, { unit: "kg" }]} sets={sets} onChange={setSets} warmup most={4} />
      <Result>{sets.map(({ values, warmup }) => `${values.join("×")}${warmup ? " é" : ""}`).join(" ")}</Result>
    </>
  );
}

const catalogue: MovementGroup[] = [
  {
    name: "Gym",
    movements: [
      { id: "pull-up", name: "Pull-up" },
      { id: "muscle-up", name: "Muscle-up" },
    ],
  },
  {
    name: "Haltéro",
    movements: [
      { id: "epaule-jete", name: "Épaulé-jeté" },
      { id: "thruster", name: "Thruster" },
    ],
  },
];

function Picker() {
  const [open, setOpen] = useState(false);
  const [done, setDone] = useState("rien");
  return (
    <>
      <Button onClick={() => setOpen(true)}>Ajouter</Button>
      <Result>{done}</Result>
      {open && (
        <MovementPicker
          groups={catalogue}
          listed={new Set(["thruster"])}
          nameLength={{ min: 2, max: 60 }}
          onAdd={(ids) => {
            setDone(ids.join(" "));
            setOpen(false);
          }}
          onCreate={(name) => setDone(`nouveau : ${name}`)}
          onClose={() => setOpen(false)}
        />
      )}
    </>
  );
}

function Replacer() {
  const [done, setDone] = useState("rien");
  return (
    <>
      <MovementReplacer
        groups={catalogue}
        replaced={{ id: "pull-up", name: "Pull-up" }}
        nameLength={{ min: 2, max: 60 }}
        onReplace={setDone}
        onCreate={setDone}
        onClose={() => setDone("fermé")}
      />
      <Result>{done}</Result>
    </>
  );
}

function Level() {
  const [level, setLevel] = useState(1);
  return (
    <LevelSlider
      label="Ma meilleure série"
      levels={[
        { mark: "0", words: "Pas encore" },
        { mark: "1", words: "1re rep · 1 rep" },
        { mark: "5", words: "En progrès · 5 reps" },
      ]}
      value={level}
      onChange={setLevel}
    />
  );
}

function Refused() {
  const load = useRef<HTMLInputElement>(null);
  const [sent, setSent] = useState(0);
  return (
    <>
      {sent > 0 && (
        <ErrorSummary
          key={sent}
          title="Le max n'a pas été enregistré : 1 point à corriger"
          errors={[{ text: "Charge : elle doit être supérieure à 0", onSelect: () => load.current?.focus() }]}
        />
      )}
      <Field label="Charge" error={sent > 0 ? "Elle doit être supérieure à 0." : undefined}>
        {(control) => <NumberInput {...control} ref={load} value="0" onChange={() => {}} />}
      </Field>
      <Button onClick={() => setSent(sent + 1)}>Enregistrer</Button>
    </>
  );
}

const sections = [
  { id: "contenu", text: "Contenu" },
  { id: "effort", text: "Effort" },
  { id: "corps", text: "Corps" },
] as const;

function Tabs() {
  const [shown, show] = useState<(typeof sections)[number]["id"]>("contenu");
  return (
    <>
      <PartTabs name="Parties de la page" parts={sections} shown={shown} onShow={show} />
      {sections.map(({ id, text }) => (
        <section key={id} id={id} hidden={id !== shown}>
          <h2>{text}</h2>
        </section>
      ))}
    </>
  );
}

function Anchors() {
  return (
    <>
      <AnchorBar name="Sections de la page" sections={sections} />
      {sections.map(({ id, text }) => (
        <section key={id} id={id} className="anchor-target">
          <h2>{text}</h2>
          <ol>
            {Array.from({ length: 30 }, (_, line) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: only there to make the page long.
              <li key={line}>{text}</li>
            ))}
          </ol>
        </section>
      ))}
    </>
  );
}

export const scenes: Record<string, ComponentType> = {
  confirm: Confirm,
  sheet: Sheet,
  menu: Menu,
  duration: Duration,
  measure: Measure,
  time: Time,
  stepper: Rounds,
  sets: Sets,
  picker: Picker,
  replacer: Replacer,
  level: Level,
  refused: Refused,
  tabs: Tabs,
  anchors: Anchors,
};
