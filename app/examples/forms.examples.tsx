import { AmrapResult, type LastRound } from "../src/components/AmrapResult";
import { Check } from "../src/components/Check";
import { ChoiceGroup } from "../src/components/ChoiceGroup";
import { Computed } from "../src/components/Computed";
import { DateField } from "../src/components/DateField";
import { DurationWheel } from "../src/components/DurationWheel";
import { EntryTile } from "../src/components/EntryTile";
import { ErrorSummary } from "../src/components/ErrorSummary";
import { FeelField } from "../src/components/FeelField";
import { FeelLine } from "../src/components/FeelLine";
import { Field } from "../src/components/Field";
import { FieldNote } from "../src/components/FieldNote";
import { LevelSlider } from "../src/components/LevelSlider";
import { MovementPicker } from "../src/components/MovementPicker";
import { MovementReplacer } from "../src/components/MovementReplacer";
import { NumberField } from "../src/components/NumberField";
import { NumberInput } from "../src/components/NumberInput";
import { RadioList } from "../src/components/RadioList";
import { SearchField } from "../src/components/SearchField";
import { SegmentedChoice } from "../src/components/SegmentedChoice";
import { SelectField } from "../src/components/SelectField";
import { TextArea } from "../src/components/TextArea";
import { TextField } from "../src/components/TextField";
import { TimeField } from "../src/components/TimeField";
import type { Examples } from "./example";
import { Held } from "./Held";

const none = () => {};
const values = (...texts: string[]) => texts.map((text) => ({ value: text, text }));

const catalogue = [
  {
    name: "Gym",
    movements: [
      { id: "back-lunge", name: "Back lunge" },
      { id: "pull-up", name: "Pull-up" },
      { id: "walking-lunge", name: "Walking lunge" },
      { id: "muscle-up", name: "Muscle-up" },
    ],
  },
  {
    name: "Haltéro",
    movements: [
      { id: "overhead-lunge", name: "Overhead lunge" },
      { id: "thruster", name: "Thruster" },
    ],
  },
];
const nameLength = { min: 2, max: 60 };

function Picker() {
  return (
    <MovementPicker
      groups={catalogue}
      listed={new Set(["pull-up", "walking-lunge"])}
      nameLength={nameLength}
      onAdd={none}
      onCreate={none}
      onClose={none}
    />
  );
}

const longForm = "the long form of a session, which the site keeps for a photo and a browser without script";

export default {
  specimen: "forms",
  leftOut: {
    "s-cond": "a rule of the stylesheet for a page without script: a screen shows what it needs",
    "s-type": longForm,
  },
  examples: [
    {
      section: "s-last-round",
      render: () => (
        <>
          <LastRoundHeld start="partial" extra="407" />
          <LastRoundHeld start="full" extra="0" />
        </>
      ),
    },
    {
      section: "s-field",
      render: () => (
        <>
          <DateField label="Date" value="2026-12-04" max="2026-12-04" onChange={none} />
          <TextField label="Titre" optional value="WOD du jeudi" maxLength={100} onChange={none} />
          <TextField
            label="Nom du lift"
            value=""
            maxLength={60}
            hint="De 2 à 60 caractères, de préférence le nom anglais habituel. Le lift sera ajouté pour tout le groupe."
            onChange={none}
          />
          <SelectField
            label="Lift"
            value="Back squat"
            options={values("Back squat", "Bench press", "Clean and jerk")}
            onChange={none}
          />
          <TextArea
            label="WOD"
            value={"21-15-9\nThrusters (43 kg)\nPull-ups"}
            maxLength={2000}
            hint="Mouvements, reps et charges, comme au tableau."
            onChange={none}
          />
          <TextArea label="Note" optional rows={2} value="" maxLength={300} onChange={none} />
        </>
      ),
    },
    {
      section: "s-invalid",
      render: () => (
        <>
          <DateField
            label="Date"
            value="2026-12-05"
            max="2026-12-04"
            error={"La date ne peut pas être dans le futur. Aujourd'hui\u00a0: 4 décembre 2026."}
            onChange={none}
          />
          <SelectField
            label="Lift"
            value="Choisir un lift"
            options={values("Choisir un lift", "Back squat")}
            error="Choisis un lift."
            onChange={none}
          />
          <TextArea label="Description" rows={2} value="" error="Décris ce que tu as fait." onChange={none} />
        </>
      ),
    },
    {
      section: "s-disabled",
      render: () => (
        <>
          <TextField
            label="Lift"
            value="Back squat"
            disabled
            hint="Le lift d'un record ne peut pas être changé."
            onChange={none}
          />
          <SelectField label="Type" value="Force" options={values("Force")} disabled onChange={none} />
          <TextArea label="Note" rows={2} value="Barre basse, ceinture." disabled onChange={none} />
        </>
      ),
    },
    {
      section: "s-num",
      without: {
        ":scope > :nth-child(6)": longForm,
        ":scope > :nth-child(7)": `the run, and ${longForm}`,
        ".inline-fields": longForm,
      },
      render: () => (
        <>
          <NumberField
            label="Charge"
            value="97,5"
            unit="kg"
            decimal
            maxLength={6}
            hint="En kg, virgule ou point, deux décimales au plus."
            onChange={none}
          />
          <Held start="12">
            {(value, set) => (
              <SegmentedChoice
                label="Durée"
                look="tiles"
                options={values("6", "8", "10", "12", "15", "16", "18", "20", "24", "30")}
                value={value}
                onChange={set}
              />
            )}
          </Held>
          <Held start="2:00">
            {(value, set) => (
              <SegmentedChoice
                label="Repos"
                look="tiles-4"
                options={values("1:30", "2:00")}
                value={value}
                onChange={set}
              />
            )}
          </Held>
          <Held start={12 * 60}>
            {(value, set) => (
              <DurationWheel
                name="Durée"
                minutesName={"Durée\u00a0: minutes"}
                value={value}
                least={11 * 60}
                most={13 * 60}
                onChange={set}
              />
            )}
          </Held>
          <Held start="13:42">
            {(value, set) => (
              <TimeField
                label="Temps"
                hint={"Tape les chiffres à la suite\u00a0: 1342 pour 13:42."}
                value={value}
                onChange={set}
              />
            )}
          </Held>
          <Computed label="Durée totale">10:00</Computed>
          <Field label="Résultat">
            {(control) => (
              <>
                <div className="with-unit">
                  <NumberInput {...control} aria-describedby="info" width={6} value="120" onChange={none} />
                  <span className="unit">reps</span>
                </div>
                <FieldNote id="info">
                  Ce score n'a pas l'air de correspondre à la somme des mouvements (113 reps). Tu peux l'enregistrer
                  quand même.
                </FieldNote>
              </>
            )}
          </Field>
        </>
      ),
    },
    {
      section: "s-seg",
      render: () => (
        <>
          <Held start="3">
            {(value, set) => (
              <SegmentedChoice
                label="Type de max"
                options={[
                  { value: "1", text: "1RM" },
                  { value: "3", text: "3RM" },
                  { value: "5", text: "5RM" },
                ]}
                value={value}
                onChange={set}
              />
            )}
          </Held>
          <SegmentedChoice
            label="Résultat"
            hint={"«\u00a0Cap atteint\u00a0» est possible seulement si un time cap est renseigné."}
            options={[
              { value: "finished", text: "Terminé" },
              { value: "capped", text: "Cap atteint", disabled: true },
            ]}
            value="finished"
            onChange={none}
          />
        </>
      ),
    },
    {
      section: "s-check",
      without: { "label:nth-child(n+4)": "the answers of a question go with it: the next example" },
      render: () => (
        <>
          <Held start={false}>
            {(value, set) => (
              <Check checked={value} onChange={set}>
                Garder le texte du WOD en changeant de type
              </Check>
            )}
          </Held>
          <Held start={true}>
            {(value, set) => (
              <Check checked={value} onChange={set}>
                Garder le texte du WOD en changeant de type
              </Check>
            )}
          </Held>
          <Check checked={false} disabled onChange={none}>
            Option indisponible
          </Check>
        </>
      ),
    },
    {
      section: "s-check",
      demo: 1,
      render: () => (
        <Held start="strap">
          {(value, set) => (
            <RadioList
              label="Capteur cardio de tes séances"
              options={[
                { value: "strap", text: "Ceinture cardio", note: "H10, H9 ou une autre ceinture, à chaque séance." },
                { value: "wrist", text: "Poignet", note: "Le capteur de la montre, sans ceinture." },
              ]}
              value={value}
              onChange={set}
            />
          )}
        </Held>
      ),
    },
    {
      section: "s-filter",
      without: {
        "button, [role=status]": "the lists of the app filter as the athlete types, as the movement picker does",
      },
      render: () => (
        <Held start="clean">
          {(value, set) => <SearchField label="Filtrer par nom" value={value} onChange={set} />}
        </Held>
      ),
    },
    {
      section: "s-choice",
      without: { ".choice-groups:nth-child(2)": "the same after a search: MovementPicker, in the next examples" },
      render: () => (
        <div className="choice-groups">
          <ChoiceGroup name="Cardio" count={7} open={false} onToggle={none}>
            <li>Run</li>
          </ChoiceGroup>
          <Held start={true}>
            {(open, set) => (
              <ChoiceGroup name="Gym" count={22} open={open} onToggle={set}>
                <li>
                  <Check checked={false} onChange={none}>
                    Muscle-up
                  </Check>
                </li>
                <li>
                  <Check checked={false} onChange={none}>
                    Pull-up<span className="muted small"> · déjà dans la partie</span>
                  </Check>
                </li>
                <li>
                  <Check checked onChange={none}>
                    Ring row
                  </Check>
                </li>
              </ChoiceGroup>
            )}
          </Held>
          <ChoiceGroup name="Haltéro" count={30} open={false} onToggle={none}>
            <li>Thruster</li>
          </ChoiceGroup>
        </div>
      ),
    },
    { section: "s-choice", demo: 1, render: () => <Picker /> },
    { section: "s-choice", demo: 2, render: () => <Picker /> },
    {
      section: "s-choice",
      demo: 3,
      render: () => (
        <MovementReplacer
          groups={catalogue}
          replaced={{ id: "pull-up", name: "Pull-up" }}
          nameLength={nameLength}
          onReplace={none}
          onCreate={none}
          onClose={none}
        />
      ),
    },
    {
      section: "s-level",
      render: () => (
        <div className="card stack">
          <Held start={3}>
            {(value, set) => (
              <LevelSlider
                label="Ma meilleure série"
                levels={[
                  { mark: "0", words: "Pas encore" },
                  { mark: "1", words: "1re rep · 1 rep" },
                  { mark: "3", words: "En progrès · 3 reps" },
                  { mark: "5", words: "En progrès · 5 reps" },
                  { mark: "10", words: "Acquis · 10 reps" },
                ]}
                value={value}
                onChange={set}
              />
            )}
          </Held>
        </div>
      ),
    },
    {
      section: "s-summary",
      render: () => (
        <>
          <ErrorSummary
            title={"Le max n'a pas été enregistré\u00a0: 2 points à corriger"}
            errors={[
              { text: "Date\u00a0: la date ne peut pas être dans le futur", onSelect: none },
              { text: "Charge\u00a0: elle doit être supérieure à 0 et ne pas dépasser 500 kg", onSelect: none },
            ]}
          />
          <ErrorSummary
            title={"Le max n'a pas été enregistré\u00a0: 1 point à corriger"}
            errors={[{ text: "Date\u00a0: la date ne peut pas être dans le futur", onSelect: none }]}
          />
        </>
      ),
    },
    {
      section: "s-feel",
      render: () => (
        <>
          <Held<number | null> start={4}>
            {(value, set) => <FeelField scale="fatigue" value={value} onChange={set} />}
          </Held>
          <Held<number | null> start={2}>
            {(value, set) => <FeelField scale="soreness" value={value} onChange={set} />}
          </Held>
        </>
      ),
    },
    {
      section: "s-feel-line",
      render: () => (
        <>
          <FeelLine fatigue={4} soreness={2} onEdit={none} />
          <FeelLine fatigue={null} soreness={0} onEdit={none} />
          <FeelLine fatigue={null} soreness={null} onEdit={none} />
        </>
      ),
    },
  ],
} satisfies Examples;

function LastRoundHeld({ start, extra }: { start: LastRound; extra: string }) {
  return (
    <Held start={{ rounds: "5", lastRound: start, run: "400", pull: "7" }}>
      {(form, set) => (
        <AmrapResult
          rounds={form.rounds}
          onRounds={(rounds) => set({ ...form, rounds })}
          extra={extra}
          lastRound={form.lastRound}
          onLastRound={(lastRound) => set({ ...form, lastRound })}
        >
          <EntryTile movement="Run" value={form.run} onChange={(run) => set({ ...form, run })} outOf="400 m" />
          <EntryTile movement="Pull-up" value={form.pull} onChange={(pull) => set({ ...form, pull })} outOf="10" />
        </AmrapResult>
      )}
    </Held>
  );
}
