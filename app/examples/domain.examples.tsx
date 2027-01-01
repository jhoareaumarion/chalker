import { AdjustedValue } from "../src/components/AdjustedValue";
import { AdviceDone } from "../src/components/AdviceDone";
import { AdviceFinding } from "../src/components/AdviceFinding";
import { AdviceNote } from "../src/components/AdviceNote";
import { Alert } from "../src/components/Alert";
import { Button } from "../src/components/Button";
import { ButtonRow } from "../src/components/ButtonRow";
import { ChangedValue } from "../src/components/ChangedValue";
import { Check } from "../src/components/Check";
import { ChipLinks } from "../src/components/ChipLinks";
import { Delta } from "../src/components/Delta";
import { EquipmentPictogram } from "../src/components/EquipmentPictogram";
import { FigurePictogram } from "../src/components/FigurePictogram";
import { Figures } from "../src/components/Figures";
import { Gauge, type GaugeCell } from "../src/components/Gauge";
import { GearBar } from "../src/components/GearBar";
import { GearList } from "../src/components/GearList";
import { HeartRateChart, type HeartRateChartProps } from "../src/components/HeartRateChart";
import { LiftGroup } from "../src/components/LiftGroup";
import { LiftHead } from "../src/components/LiftHead";
import { LiftPictogram } from "../src/components/LiftPictogram";
import { LiftRow } from "../src/components/LiftRow";
import { LinkButton } from "../src/components/LinkButton";
import { List } from "../src/components/List";
import { LoadTile } from "../src/components/LoadTile";
import { MaxTile } from "../src/components/MaxTile";
import { MuscleCard } from "../src/components/MuscleCard";
import { type MuscleIntensities, MuscleMap } from "../src/components/MuscleMap";
import { PartHeading } from "../src/components/PartHeading";
import { Pick } from "../src/components/Pick";
import { Picks } from "../src/components/Picks";
import { PlatePictogram } from "../src/components/PlatePictogram";
import { ProgressRing } from "../src/components/ProgressRing";
import { PrTryCard } from "../src/components/PrTryCard";
import { type PrTry, PrTryCounts } from "../src/components/PrTryCounts";
import { PrTryLine } from "../src/components/PrTryLine";
import { PrTrySaved } from "../src/components/PrTrySaved";
import { RatioSeries } from "../src/components/RatioSeries";
import { RecordRow } from "../src/components/RecordRow";
import { Segments } from "../src/components/Segments";
import { SessionAdvice } from "../src/components/SessionAdvice";
import { SessionRpe } from "../src/components/SessionRpe";
import { SetLines } from "../src/components/SetLines";
import { SkillLegend } from "../src/components/SkillLegend";
import { SkillsetPictogram } from "../src/components/SkillsetPictogram";
import { SkillsetTile } from "../src/components/SkillsetTile";
import { Tag } from "../src/components/Tag";
import { TextLink } from "../src/components/TextLink";
import { WatchOffer } from "../src/components/WatchOffer";
import { WeightNote } from "../src/components/WeightNote";
import { ZoneBar } from "../src/components/ZoneBar";
import { ZoneList } from "../src/components/ZoneList";
import type { Examples } from "./example";
import { Held } from "./Held";

const longForm = "the long form of a session: the site keeps it for a photo and for a page without script";
const charts = "a chart: how the app draws them is not decided";
const tree = "the drawing of the skill tree comes with its screen";
const nothing = () => {};

const cells = (done: number, started: number, empty: number): GaugeCell[] => [
  ...Array<GaugeCell>(done).fill("done"),
  ...Array<GaugeCell>(started).fill("started"),
  ...Array<GaugeCell>(empty).fill("empty"),
];

const tries: readonly (PrTry & { gain: string })[] = [
  { reps: "1RM", record: "105 kg", estimate: "110 kg", gain: "+5 %" },
  { reps: "3RM", record: "95 kg", estimate: "100 kg", gain: "+5 %" },
  { reps: "5RM", record: "87,5 kg", estimate: "95 kg", gain: "+9 %" },
];

const lifts: readonly (readonly [string, MuscleIntensities])[] = [
  ["Back squat", { abs: 1, quads: 3, calves: 1, erectors: 2, glutes: 3, hamstrings: 2 }],
  ["Front squat", { traps: 1, abs: 2, quads: 3, calves: 1, erectors: 2, glutes: 3, hamstrings: 1 }],
  ["Overhead squat", { traps: 2, delts: 2, abs: 2, quads: 3, triceps: 1, erectors: 2, glutes: 3, hamstrings: 1 }],
  ["Thruster", { traps: 1, delts: 3, abs: 2, quads: 3, triceps: 2, erectors: 2, glutes: 3 }],
  ["Deadlift", { traps: 2, forearms: 2, abs: 1, quads: 2, calves: 1, lats: 2, erectors: 3, glutes: 3, hamstrings: 3 }],
  ["Sumo deadlift", { traps: 2, forearms: 2, abs: 1, quads: 3, lats: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  ["Romanian deadlift", { traps: 1, forearms: 2, abs: 1, lats: 2, erectors: 3, glutes: 3, hamstrings: 3 }],
  ["Hip thrust", { abs: 1, quads: 2, erectors: 1, glutes: 3, hamstrings: 2 }],
  ["Bench press", { delts: 2, pecs: 3, forearms: 1, triceps: 3, lats: 1 }],
  ["Strict press", { traps: 2, delts: 3, pecs: 1, abs: 2, triceps: 3, erectors: 1, glutes: 1 }],
  ["Push press", { traps: 2, delts: 3, abs: 2, quads: 2, calves: 1, triceps: 3, erectors: 1, glutes: 2 }],
  ["Push jerk", { traps: 2, delts: 3, abs: 2, quads: 2, calves: 1, triceps: 3, erectors: 1, glutes: 2 }],
  ["Split jerk", { traps: 2, delts: 3, abs: 2, quads: 2, calves: 1, triceps: 3, erectors: 1, glutes: 2 }],
  ["Clean", { traps: 3, forearms: 1, abs: 1, quads: 3, calves: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  ["Squat clean", { traps: 3, forearms: 1, abs: 1, quads: 3, calves: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  ["Power clean", { traps: 3, forearms: 1, abs: 1, quads: 2, calves: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  ["Hang power clean", { traps: 3, forearms: 1, abs: 1, quads: 2, calves: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  [
    "Clean and jerk",
    { traps: 3, delts: 2, abs: 2, quads: 3, calves: 2, triceps: 2, erectors: 3, glutes: 3, hamstrings: 2 },
  ],
  ["Snatch", { traps: 3, delts: 2, abs: 2, quads: 3, calves: 2, triceps: 2, erectors: 3, glutes: 3, hamstrings: 2 }],
  [
    "Power snatch",
    { traps: 3, delts: 2, abs: 2, quads: 2, calves: 2, triceps: 2, erectors: 3, glutes: 3, hamstrings: 2 },
  ],
  [
    "Hang power snatch",
    { traps: 3, delts: 2, abs: 2, quads: 2, calves: 1, triceps: 2, erectors: 3, glutes: 3, hamstrings: 2 },
  ],
  ["Sots press", { traps: 2, delts: 3, abs: 2, quads: 2, triceps: 3, erectors: 2, glutes: 2 }],
];

const why = (low: boolean) => (
  <>
    <h3 className="prep-section">Pourquoi</h3>
    <ul className="prep-findings">
      <AdviceFinding
        measure="nights"
        drives={low}
        title={low ? "Ta VFC est sous tes valeurs" : "Ta VFC est dans tes valeurs"}
        facts={[low ? "54 ms sur 7 nuits, −8 %" : "58 ms sur 7 nuits, −2 %", "habituel 56–62 ms"]}
      />
      <AdviceFinding measure="sleep" title="Ta nuit est habituelle" facts={["7h30 de sommeil · habituel 7h20"]} />
    </ul>
  </>
);
const yours = <AdviceNote>Comparé à tes 4 semaines d’avant. C’est toi qui choisis.</AdviceNote>;

/** The workout of the specimen. */
const heartRate: HeartRateChartProps = {
  name: "Fréquence cardiaque de 18:05 à 18:57\u202f: moyenne 131 bpm, max 184 bpm à 18:48. Zones 1 à 5 en bandes de fond.",
  bands: [
    { zone: 1, y: 91, height: 19.8 },
    { zone: 2, y: 71.3, height: 19.8 },
    { zone: 3, y: 51.5, height: 19.8 },
    { zone: 4, y: 31.8, height: 19.8 },
    { zone: 5, y: 12, height: 19.8 },
  ],
  ticks: [
    { y: 105.6, value: 100 },
    { y: 64, value: 140 },
    { y: 22.4, value: 180 },
  ],
  times: [
    { x: 26, time: "18:05" },
    { x: 73.3, time: "18:15" },
    { x: 120.6, time: "18:25" },
    { x: 167.9, time: "18:35" },
    { x: 215.2, time: "18:45" },
    { x: 262.5, time: "18:55" },
  ],
  lines: [
    "26.0,108.4 27.2,105.9 28.4,101.1 29.5,101.5 30.7,98.7 31.9,99.7 33.1,102.1 34.3,102.1 35.5,106.0 36.6,106.0 37.8,108.6 39.0,108.5 40.2,106.0 41.4,102.2 42.6,102.2 43.7,98.5 44.9,93.7 46.1,89.7 47.3,89.5 48.5,89.7 49.7,87.7 50.8,92.9 52.0,91.4 53.2,95.7 54.4,97.9 55.6,98.8 56.8,97.8 57.9,94.4 59.1,94.7 60.3,90.0 61.5,86.5 62.7,84.5 63.8,81.3 65.0,81.8 66.2,81.5 67.4,81.5 68.6,81.1 69.8,84.0 70.9,86.4 72.1,86.7 73.3,87.9 74.5,88.0 75.7,84.4 76.9,82.3 78.0,81.1 79.2,76.4 80.4,73.7 81.6,69.9 82.8,90.6 84.0,77.8 85.1,55.8 86.3,78.5 87.5,91.9 88.7,82.2 89.9,86.9 91.0,87.2 92.2,90.4 93.4,88.8 94.6,90.5 95.8,76.6 97.0,56.2 98.1,77.7 99.3,90.8 100.5,82.8 101.7,85.1 102.9,87.3 104.1,87.0 105.2,87.6 106.4,91.7 107.6,76.2 108.8,59.6 110.0,76.1 111.2,91.0 112.3,81.2 113.5,84.1 114.7,88.0 115.9,88.9 117.1,88.8 118.2,93.6 119.4,77.1 120.6,59.1 121.8,78.5 123.0,93.4 124.2,82.1 125.3,87.0 126.5,88.2 127.7,88.9 128.9,87.9 130.1,93.3 131.3,77.1 132.4,57.6 133.6,75.3 134.8,90.2 136.0,81.7 137.2,86.3 138.4,87.5 139.5,89.0 140.7,87.9 141.9,89.7 143.1,78.4 144.3,59.1 145.5,78.0 146.6,92.7 147.8,83.3 149.0,85.0 150.2,88.1 151.4,90.5 152.5,89.8 153.7,85.3 154.9,86.1 156.1,86.0 157.3,88.7 158.5,91.0 159.6,92.1 160.8,93.4 162.0,97.6 163.2,95.6 164.4,97.7 165.6,98.8 166.7,100.7 167.9,59.0 169.1,55.8 170.3,52.6 171.5,46.8 172.7,48.2 173.8,50.1 175.0,52.8 176.2,55.6 177.4,54.9 178.6,53.2 179.8,49.0 180.9,44.6 182.1,43.5 183.3,44.0 184.5,48.7 185.7,47.9 186.8,49.3 188.0,48.7 189.2,43.9 190.4,39.5 191.6,37.9 192.8,40.2 193.9,40.4 195.1,42.7 196.3,45.6 197.5,43.2 198.7,40.6 199.9,36.4 201.0,33.5 202.2,34.8 203.4,35.6 204.6,41.4 205.8,43.0 207.0,37.1 208.1,34.7 209.3,32.0 210.5,28.2 211.7,31.1 212.9,31.9 214.0,33.2 215.2,35.0 216.4,34.0 217.6,31.8 218.8,27.0 220.0,25.3 221.1,23.2 222.3,27.0 223.5,29.3 224.7,32.7 225.9,31.7 227.1,25.5 228.2,20.3 229.4,18.1 230.6,18.4 231.8,21.0 233.0,24.6 234.2,27.7 235.3,33.9 236.5,41.3 237.7,48.7 238.9,54.2 240.1,58.2 241.2,62.8 242.4,65.0 243.6,67.6 244.8,73.1 246.0,74.0 247.2,76.6 248.3,79.2 249.5,83.9 250.7,86.5 251.9,88.3 253.1,90.1 254.3,91.5 255.4,91.2 256.6,91.2 257.8,92.6 259.0,95.1 260.2,95.3 261.4,95.5 262.5,99.2 263.7,97.5 264.9,97.1 266.1,98.1 267.3,98.8 268.5,100.4 269.6,102.0 270.8,99.8"
      .split(" ")
      .map((point) => point.split(",").map(Number))
      .map(([x = 0, y = 0]) => ({ x, y })),
  ],
  peak: { x: 229.4, y: 18.1, name: "Max 184 bpm, à 18:48" },
};

export default {
  specimen: "domain",
  leftOut: {
    "s-scard": "replaced by the session card that leads to its page: SessionCard",
    "s-part": longForm,
    "s-prsession 1": "drawn before the site's chart changed; LoadChart draws what Prs/PrChart.cs draws (pr-charts)",
    "s-trends": `${charts}; the figures above them are Figures`,
    "s-trends-home": "the site has the tiles of « Forme » in its place: KpiTile",
    "s-tree": tree,
  },
  examples: [
    {
      section: "s-effort",
      without: { ".part-bar": longForm },
      render: () => (
        <section className="card stack">
          <LiftHead lift="Deadlift" max="180 kg" />
          <SetLines
            sets={[
              { id: "1", text: "1 × 5 @ 100 kg", effort: { effort: "reserve", percent: 56 } },
              { id: "2", text: "1 × 2 @ 165 kg", effort: { effort: "near", percent: 92 } },
              { id: "3", text: "1 × 1 @ 182,5 kg", effort: { effort: "beyond", percent: 101 } },
            ]}
          />
          <LiftHead lift="Front squat" max="121 kg" estimatedFrom="(3RM)" />
          <SetLines
            sets={[
              { id: "1", text: "3 × 3 @ 80 kg", effort: { effort: "reserve", percent: 66 } },
              {
                id: "2",
                text: "5 × 1, max 90 kg",
                loads: [
                  { text: "70", isMax: false, failed: false },
                  { text: null, isMax: false, failed: false },
                  { text: "85", isMax: false, failed: false },
                  { text: "90 kg", isMax: true, failed: false },
                  { text: "95 kg", isMax: false, failed: true },
                ],
              },
            ]}
          />
        </section>
      ),
    },
    {
      section: "s-weight-context",
      without: { ".lift-head": "LiftHead, in the example of the effort" },
      render: () => (
        <section className="card stack-sm">
          <WeightNote icon>PR de 105 kg le 14 nov. 2026, à 84,5 kg. Tu pèses 82,3 kg aujourd'hui.</WeightNote>
          <WeightNote>
            À ton poids d'aujourd'hui, ton meilleur ratio (1,30 × ton poids, juin 2026) vaut ≈ 107 kg.
          </WeightNote>
        </section>
      ),
    },
    {
      section: "s-ratio-series",
      render: () => (
        <section className="card stack-sm">
          <h3 className="item-title">Back squat</h3>
          <RatioSeries
            name="1RM"
            records={[
              { record: "12 juin 2026 · 115 kg", ratio: "1,34 × ton poids", weight: "(85,9 kg)" },
              { record: "18 sept. 2026 · 120 kg", ratio: "1,42 × ton poids", weight: "(84,3 kg)" },
            ]}
          />
        </section>
      ),
    },
    {
      section: "s-session-effort",
      render: () => (
        <section className="card stack-sm" aria-labelledby="effort">
          <PartHeading level="h3" id="effort">
            Effort
          </PartHeading>
          <SessionRpe rpe={7} />
          <Figures
            items={[{ term: "Charge", value: "350", unit: "UA", hint: "RPE 7 × 50 min · durée de la séance lancée" }]}
          />
          <WatchOffer
            question="Séance Polar de 18 h 05, 52 min : l’associer ?"
            note="Entraînement · moyenne 131 bpm"
            onLink={nothing}
            onIgnore={nothing}
          />
        </section>
      ),
    },
    {
      section: "s-session-effort",
      demo: 1,
      render: () => (
        <div className="card stack-sm">
          <WatchOffer
            onCard
            question="Séance Polar de 18 h 05, 52 min : l’associer ?"
            onLink={nothing}
            onIgnore={nothing}
          />
        </div>
      ),
    },
    {
      section: "s-session-effort",
      demo: 2,
      render: () => (
        <section className="card stack-sm" aria-labelledby="watch">
          <PartHeading level="h3" id="watch">
            Effort
          </PartHeading>
          <div className="effort-watch stack-sm">
            <h3 className="label">Montre</h3>
            <p className="muted small num">Polar · ceinture cardio · 18:05 – 18:57 · 52 min</p>
            <Figures items={[{ term: "Dose cardio", value: "126", hint: "Minutes par zone × 1 à 5" }]} />
            <h3 className="label">Fréquence cardiaque</h3>
            <p className="muted small">Moyenne 131 bpm · max 184 bpm</p>
            <HeartRateChart {...heartRate} />
            <h3 className="label" id="zones">
              Temps par zone
            </h3>
            <ZoneList
              labelledBy="zones"
              zones={[
                { zone: 5, range: "171–190", time: "4 min", share: 19 },
                { zone: 4, range: "152–170", time: "9 min", share: 43 },
                { zone: 3, range: "133–151", time: "5 min", share: 24 },
                { zone: 2, range: "114–132", time: "21 min", share: 100 },
                { zone: 1, range: "95–113", time: "13 min", share: 62 },
              ]}
            />
            <Alert kind="warn">Fréquence mesurée au poignet : peu fiable en force et en WOD.</Alert>
            <div>
              <Button small look="ghost" icon="i-x">
                Dissocier
              </Button>
            </div>
          </div>
        </section>
      ),
    },
    {
      section: "s-session-effort",
      demo: 3,
      render: () => (
        <div className="card stack-sm">
          <div className="stack-sm">
            <p className="muted small num">Montre · 52 min · charge 364 UA · dose cardio 126</p>
            <ZoneBar
              name="Temps par zone : Z1 13 min, Z2 21 min, Z3 5 min, Z4 9 min, Z5 4 min"
              zones={[
                { zone: 1, minutes: 13 },
                { zone: 2, minutes: 21 },
                { zone: 3, minutes: 5 },
                { zone: 4, minutes: 9 },
                { zone: 5, minutes: 4 },
              ]}
            />
          </div>
        </div>
      ),
    },
    {
      section: "s-prs",
      render: () => (
        <ul className="stack">
          <li>
            <LiftGroup name="Squat">
              <LiftRow
                href="#s-prs"
                lift="Back squat"
                records={[
                  { reps: "1RM", load: "105", unit: "kg", date: "14/11/2026", estimate: "110" },
                  { reps: "3RM", load: "102,5", unit: "kg", date: "02/10/2026" },
                  { reps: "5RM", load: "87,5", unit: "kg", date: "18/09/2026", estimate: "95" },
                ]}
                source="D’après 5 × 95 kg, For Time du 21 déc."
              />
            </LiftGroup>
          </li>
          <li>
            <LiftGroup name="Autres lifts">
              <LiftRow
                href="#s-prs"
                lift="Single-arm dumbbell overhead walking lunge with a long name"
                records={[
                  { reps: "1RM", load: "22,5", unit: "kg", date: "17/10/2026" },
                  { reps: "3RM", unit: "kg" },
                  { reps: "5RM", unit: "kg" },
                ]}
              />
            </LiftGroup>
          </li>
        </ul>
      ),
    },
    {
      section: "s-pick",
      without: { ".if-achieved-hidden": "a rule of the stylesheet for a page without script" },
      render: () => (
        <>
          <Picks>
            <Pick
              skillset="pulling"
              name="Tirage"
              picture={<SkillsetPictogram skillset="pulling" />}
              gauge={<Gauge cells={cells(5, 2, 5)} />}
              note="5 sur 12 acquis"
              checked
              onChange={nothing}
            />
            <Pick
              skillset="inversion"
              name="Inversion"
              picture={<SkillsetPictogram skillset="inversion" />}
              gauge={<Gauge cells={cells(2, 1, 4)} />}
              note="2 sur 7 acquis"
              checked={false}
              onChange={nothing}
            />
            <Pick
              skillset="legs"
              name="Jambes"
              picture={<SkillsetPictogram skillset="legs" />}
              gauge={<Gauge cells={cells(2, 0, 0)} />}
              note="2 sur 2 acquis"
              checked={false}
              onChange={nothing}
              disabled
            />
          </Picks>
          <div className="renfo-choice stack">
            <Check checked={false} onChange={nothing}>
              Afficher aussi les skills acquis
            </Check>
            <Picks look="row" skillset="pulling">
              {[
                ["Kipping pull-up", "En progrès · 2/5"],
                ["Strict pull-up", "1re rep · 1/3"],
                ["Box chest-to-bar pull-up", "Disponible"],
                ["Chest-to-bar pull-up", "Verrouillé"],
              ].map(([skill = "", note = ""], at) => (
                <Pick
                  key={skill}
                  name={skill}
                  picture={<FigurePictogram movement={skill} />}
                  note={note}
                  checked={at === 0}
                  onChange={nothing}
                />
              ))}
            </Picks>
          </div>
        </>
      ),
    },
    {
      section: "s-pick",
      demo: 1,
      render: () => (
        <div className="achieved-group">
          <p className="eyebrow" id="achieved">
            Déjà acquis
          </p>
          <Picks look="row" labelledBy="achieved">
            <Pick
              achieved
              name="Ring row"
              picture={<FigurePictogram movement="Ring row" />}
              note="Acquis"
              checked={false}
              onChange={nothing}
            />
          </Picks>
        </div>
      ),
    },
    {
      section: "s-prsession",
      render: () => (
        <Picks look="lifts">
          <Pick
            name="Back squat"
            picture={<LiftPictogram lift="Back squat" />}
            note="PR 105 kg"
            warning="Gêne Deadlift"
            checked
            onChange={nothing}
          />
          <Pick
            name="Front squat"
            picture={<LiftPictogram lift="Front squat" />}
            note="3RM 82,5 kg"
            warning="Gêne tes 2 lifts"
            checked={false}
            onChange={nothing}
          />
        </Picks>
      ),
    },
    {
      section: "s-benchmark",
      render: () => (
        <>
          <p>
            <Tag look="modified">modifié</Tag>
          </p>
          <p>
            21-15-9 Thruster – <ChangedValue value="35 kg" was="43 kg prescrits" />
          </p>
          <p>
            <Delta better>−24 s · −8,1 %</Delta> <Delta better={false}>+7 s · +2,4 %</Delta>{" "}
            <Tag>Variation normale</Tag>
          </p>
        </>
      ),
    },
    {
      section: "s-level",
      render: () => (
        <Picks>
          <Held start="120">
            {(value, set) => <LoadTile lift="Back squat" value={value} onChange={set} unit="kg" />}
          </Held>
          <Held start="1OO">
            {(value, set) => (
              <LoadTile
                lift="Front squat"
                value={value}
                onChange={set}
                unit="kg"
                error="La charge doit être un nombre, par exemple 102,5."
              />
            )}
          </Held>
        </Picks>
      ),
    },
    {
      section: "s-level",
      demo: 1,
      render: () => (
        <Picks look="three">
          <SkillsetTile
            skillset="pulling"
            name="Tirage"
            achieved={10}
            total={13}
            count="10 sur 13"
            label="Tirage : 10 skills acquis sur 13"
          />
          <SkillsetTile
            skillset="pushing"
            name="Poussée et anneaux"
            achieved={5}
            total={7}
            count="5 sur 7"
            label="Poussée et anneaux : 5 skills acquis sur 7"
          />
          <MaxTile lift="Back squat" record={{ reps: "1RM", load: "120", unit: "kg" }} />
          <MaxTile lift="Deadlift" record={{ reps: "1RM", load: "150", unit: "kg" }} />
        </Picks>
      ),
    },
    {
      section: "s-gear",
      render: () => (
        <div className="card stack-sm">
          <h3>Matériel</h3>
          <GearBar
            name="1 × Barre 20 kg"
            change="Changer de barre"
            open
            onOpen={nothing}
            question="Quelle barre utilises-tu ?"
          >
            <Held start="20">
              {(value, set) => (
                <Segments
                  options={["10", "15", "20"].map((kg) => ({ value: kg, text: `${kg} kg` }))}
                  value={value}
                  onChange={set}
                />
              )}
            </Held>
          </GearBar>
          <p className="eyebrow">Disques pour la barre de 20 kg</p>
          <GearList
            gears={[
              { name: "2 × 20 kg", picture: <PlatePictogram kg={20} />, note: "1 par côté" },
              { name: "4 × 10 kg", picture: <PlatePictogram kg={10} />, note: "2 par côté" },
              { name: "2 × 2,5 kg", picture: <PlatePictogram kg={2.5} />, note: "1 par côté" },
            ]}
          />
          <p className="eyebrow">Autre</p>
          <GearList
            gears={[
              { name: "2 × 12,5 kg", picture: <EquipmentPictogram equipment="dumbbell" />, note: "DB" },
              { name: "KB", picture: <EquipmentPictogram equipment="kettlebell" /> },
              { name: "Box", picture: <EquipmentPictogram equipment="box" /> },
              { name: "Anneaux", picture: <EquipmentPictogram equipment="rings" /> },
              { name: "Barre de traction", picture: <EquipmentPictogram equipment="pull-up-bar" /> },
              { name: "Élastique léger", picture: <EquipmentPictogram equipment="light-band" /> },
              { name: "Élastique moyen", picture: <EquipmentPictogram equipment="medium-band" /> },
              { name: "Élastique fort", picture: <EquipmentPictogram equipment="heavy-band" /> },
              { name: "Mur", picture: <EquipmentPictogram equipment="wall" /> },
            ]}
          />
        </div>
      ),
    },
    {
      section: "s-picto",
      render: () => (
        <ul className="card">
          {lifts.map(([lift]) => (
            <li key={lift} className="card-link lift-row">
              <h3 className="item-title item-title-split item-title-picto">
                <LiftPictogram lift={lift} />
                <span>{lift}</span>
              </h3>
            </li>
          ))}
        </ul>
      ),
    },
    {
      section: "s-liftfig",
      render: () => (
        <>
          <MuscleCard
            title="Muscles sollicités"
            muscles={{ quads: 3, glutes: 3, hamstrings: 2, erectors: 2, calves: 1, abs: 1 }}
            levels={[
              { intensity: 3, name: "Principaux", muscles: "Quadriceps, fessiers" },
              { intensity: 2, name: "Secondaires", muscles: "Ischio-jambiers, lombaires" },
              { intensity: 1, name: "En soutien", muscles: "Mollets, abdominaux" },
            ]}
          >
            Indicatif, d'après des études d'électromyographie.
          </MuscleCard>
          <MuscleCard
            title="Muscles sollicités"
            muscles={{ pecs: 3, triceps: 3, delts: 2, lats: 1, forearms: 1 }}
            levels={[
              { intensity: 3, name: "Principaux", muscles: "Pectoraux, triceps" },
              { intensity: 2, name: "Secondaires", muscles: "Épaules" },
              { intensity: 1, name: "En soutien", muscles: "Grand dorsal, avant-bras" },
            ]}
          >
            Indicatif, d'après des études d'électromyographie.
          </MuscleCard>
          <MuscleCard
            title="Volume d'entraînement"
            palette="volume"
            muscles={{
              quads: 3,
              glutes: 3,
              hamstrings: 2,
              erectors: 2,
              abs: 2,
              lats: 2,
              traps: 2,
              delts: 2,
              triceps: 2,
              calves: 1,
              pecs: 1,
              biceps: 1,
            }}
            levels={[
              { intensity: 3, name: "Élevé", muscles: "Quadriceps, fessiers" },
              {
                intensity: 2,
                name: "Moyen",
                muscles: "Ischio-jambiers, lombaires, abdominaux, grand dorsal, trapèzes, épaules, triceps",
              },
              { intensity: 1, name: "Faible", muscles: "Mollets, pectoraux, biceps" },
              { intensity: 0, name: "Aucun", muscles: "Avant-bras" },
            ]}
          >
            Moyenne par semaine, d'après tes séances réalisées sur les 21 derniers jours.
          </MuscleCard>
        </>
      ),
    },
    {
      section: "s-liftfig",
      demo: 1,
      render: () => (
        <ul className="spec-swatches">
          {lifts.map(([lift, muscles]) => (
            <li key={lift}>
              <MuscleMap muscles={muscles} />
              <p className="small">{lift}</p>
            </li>
          ))}
        </ul>
      ),
    },
    {
      section: "s-try",
      render: () => (
        <PrTryCard
          estimate="110 kg"
          possible="possible en 1RM"
          actions={
            <>
              <LinkButton small icon="i-trophy" href="#s-try">
                Prévoir une séance PR
              </LinkButton>
              <Button small look="ghost">
                Ignorer
              </Button>
            </>
          }
        >
          D’après 5 × 95 kg au <a href="#s-try">For Time du 21 déc.</a>, compté comme 5 répétitions au plus : les séries
          d’un WOD ont pu être coupées. Une estimation ; seule une tentative en fait un record.
        </PrTryCard>
      ),
    },
    {
      section: "s-tryline",
      render: () => (
        <>
          <ul className="stack-sm">
            <PrTryLine
              lift="Back squat"
              href="#s-tryline"
              source="D’après 5 × 95 kg, For Time du 21 déc."
              actions={
                <>
                  <LinkButton small icon="i-trophy" href="#s-tryline" name="Prévoir une séance PR de Back squat">
                    Prévoir
                  </LinkButton>
                  <Button small look="ghost" name="Ignorer les PR à tenter de Back squat">
                    Ignorer
                  </Button>
                </>
              }
            >
              <PrTryCounts tries={tries} />
            </PrTryLine>
          </ul>
          <PrTrySaved
            href="#s-tryline"
            title="Nouveau PR à tenter : Back squat"
            tries={tries.map(({ reps, record, estimate }) => ({ reps, record, estimate }))}
            source="D’après 5 × 95 kg du For Time. Un WOD ne fait pas de record : ses séries ont pu être coupées."
          />
        </>
      ),
    },
    {
      section: "s-prep",
      without: {
        ".prep-mini": "drawn from the nights by src/screens/run/NightCharts.tsx",
        ".prep-legend": "the legend of these drawings",
        ".run-list": "below",
      },
      render: () => (
        <>
          <SessionAdvice lighter title="Allège ta séance" reason="VFC basse sur 7 nuits" source="Polar">
            {why(true)}
            <h3 className="prep-section">Ce que ça change</h3>
            <p>Charges et volume du WOD −25 %.</p>
            {yours}
          </SessionAdvice>
          <SessionAdvice title="Séance allégée" reason="VFC basse sur 7 nuits" source="Polar">
            {why(true)}
            <h3 className="prep-section">Ce qui a changé</h3>
            <AdviceDone>Charges et volume du WOD −25 %, détail ci-dessous.</AdviceDone>
            <ButtonRow>
              <LinkButton small icon="i-x" href="#s-prep">
                Annuler l’ajustement
              </LinkButton>
            </ButtonRow>
            {yours}
          </SessionAdvice>
          <SessionAdvice title="Séance normale" reason="VFC et nuit dans tes valeurs" source="Polar">
            {why(false)}
          </SessionAdvice>
          <AdviceNote alone source="Polar">
            Encore 6 nuits avant tes valeurs habituelles.
          </AdviceNote>
        </>
      ),
    },
    {
      section: "s-prep",
      demo: 1,
      render: () => {
        const muscles = (
          <AdviceFinding
            title="Quadriceps et fessiers encore chargés"
            facts={["Fatigue estimée élevée, et Back squat au programme"]}
          />
        );
        return (
          <>
            <SessionAdvice
              open
              title="Séance normale"
              reason="VFC et nuit dans tes valeurs · 1 point à savoir"
              source="Polar"
            >
              {why(false)}
              <h3 className="prep-section">À savoir</h3>
              <ul className="prep-findings">{muscles}</ul>
              {yours}
            </SessionAdvice>
            <SessionAdvice open unconcluded title="À savoir" reason="2 points sortent de l’ordinaire">
              <ul className="prep-findings">
                {muscles}
                <AdviceFinding
                  title="Ta plus grosse charge depuis 5 semaines"
                  facts={["1\u00a0480 UA sur 7 jours, +34\u202f% vs 4 sem."]}
                />
              </ul>
              <AdviceNote>Estimé d’après tes séances notées. C’est toi qui choisis.</AdviceNote>
            </SessionAdvice>
          </>
        );
      },
    },
    {
      section: "s-prep",
      demo: 2,
      render: () => (
        <SessionAdvice open lighter title="Passe en récup active" reason="VFC bien basse sur 7 nuits" source="Polar">
          <h3 className="prep-section">Pourquoi</h3>
          <ul className="prep-findings">
            <AdviceFinding
              measure="nights"
              drives
              unusual
              title="Ta VFC est bien sous tes valeurs"
              facts={["48 ms sur 7 nuits, −19\u202f%", "habituel 56–62 ms"]}
            />
            <AdviceFinding
              measure="sleep"
              unusual
              title="Ta nuit a été courte"
              facts={["5h30 de sommeil · habituel 7h20"]}
            />
          </ul>
          {yours}
        </SessionAdvice>
      ),
    },
    {
      section: "s-prep",
      only: ".run-list",
      render: () => (
        <ol className="run-list stack-sm">
          <li className="card stack-sm">
            <h3>Force A</h3>
            <p className="muted">
              Back squat <AdjustedValue from="100" to="75 kg" />
            </p>
          </li>
          <li className="card prep-off">
            <h3>For Time B</h3>
          </li>
        </ol>
      ),
    },
    {
      section: "s-records",
      render: () => (
        <List>
          <RecordRow
            load="105 kg"
            record="current"
            gain="+2,5 kg"
            date="14 nov. 2026"
            ratio={{ value: "1,24 × ton poids", weight: "(84,5 kg)" }}
            note="Barre basse, ceinture."
            action={edit("14 nov. 2026, 105 kg")}
          />
          <RecordRow
            load="102,5 kg"
            record="past"
            gain="+2,5 kg"
            date="2 oct. 2026"
            action={edit("2 oct. 2026, 102,5 kg")}
          />
          <RecordRow
            load="100 kg"
            record="past"
            gain="premier record"
            date="10 janv. 2026"
            action={edit("10 janv. 2026, 100 kg")}
          />
          <RecordRow load="95 kg" date="20 févr. 2026" note="Sans ceinture." action={edit("20 févr. 2026, 95 kg")} />
        </List>
      ),
    },
    { section: "s-levels", only: ".legend", render: () => <SkillLegend /> },
    {
      section: "s-levels",
      only: ".ring",
      without: {
        ".mt-node": "the boxes of MiniTree, in its example",
        ".tree-fit": tree,
        ".tile-names": "a tile the site has no more",
      },
      render: () => <ProgressRing achieved={9} started={2} total={12} />,
    },
    {
      section: "s-fam",
      only: "nav",
      without: { ".tree-fit": tree, ".wide-only": "a class of the stylesheet, used as it is" },
      render: () => (
        <ChipLinks
          name="Skillset"
          links={[
            { href: "#s-fam-1", text: "Tirage", skillset: "pulling" },
            { href: "#s-fam-2", text: "Poussée et anneaux", skillset: "pushing" },
            { href: "#s-fam-3", text: "Inversion", skillset: "inversion" },
            { href: "#s-fam-4", text: "Gainage", skillset: "core" },
            { href: "#s-fam-5", text: "Jambes", skillset: "legs" },
            { href: "#s-fam-6", text: "Corde", skillset: "rope" },
          ]}
        />
      ),
    },
  ],
} satisfies Examples;

function edit(record: string) {
  return (
    <TextLink href="#s-records" icon="i-edit" name={`Modifier le record du ${record}`}>
      Modifier
    </TextLink>
  );
}
