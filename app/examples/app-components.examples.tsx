import { Alert } from "../src/components/Alert";
import { Button } from "../src/components/Button";
import { ButtonRow } from "../src/components/ButtonRow";
import { DateField } from "../src/components/DateField";
import { DayHeading } from "../src/components/DayHeading";
import { DieButton } from "../src/components/DieButton";
import type { EffortPillProps } from "../src/components/EffortPill";
import { ForceTile } from "../src/components/ForceTile";
import { Gauge } from "../src/components/Gauge";
import { Icon } from "../src/components/Icon";
import { KpiTile } from "../src/components/KpiTile";
import { LiftHead } from "../src/components/LiftHead";
import { LinkButton } from "../src/components/LinkButton";
import { LoadedBar } from "../src/components/LoadedBar";
import { MiniTree } from "../src/components/MiniTree";
import { MoreFields } from "../src/components/MoreFields";
import { MovementLine } from "../src/components/MovementLine";
import { MovementTile } from "../src/components/MovementTile";
import { MusclesTile } from "../src/components/MusclesTile";
import { NetBar } from "../src/components/NetBar";
import { PartHeading } from "../src/components/PartHeading";
import { PartTiles } from "../src/components/PartTiles";
import { PendingCard } from "../src/components/PendingCard";
import { Pick } from "../src/components/Pick";
import { Picks } from "../src/components/Picks";
import { RateChip } from "../src/components/RateChip";
import { type RenfoType, RenfoTypePictogram } from "../src/components/RenfoTypePictogram";
import { RoundBubbles } from "../src/components/RoundBubbles";
import { type Rpe, RpeChip } from "../src/components/RpeChip";
import { RpeField } from "../src/components/RpeField";
import { RunButtons } from "../src/components/RunBar";
import { RunChip } from "../src/components/RunChip";
import { RunNext } from "../src/components/RunNext";
import { RunPartRow } from "../src/components/RunPartRow";
import { RunScale } from "../src/components/RunScale";
import { RunStepper } from "../src/components/RunStepper";
import { RunTabs } from "../src/components/RunTabs";
import { RunTime } from "../src/components/RunTime";
import { RunVariant } from "../src/components/RunVariant";
import { ScoreBand } from "../src/components/ScoreBand";
import { SessionCard } from "../src/components/SessionCard";
import { SetLines } from "../src/components/SetLines";
import { SetTag } from "../src/components/SetTag";
import { SkillPrescription } from "../src/components/SkillPrescription";
import { SkillsetPicker } from "../src/components/SkillsetPicker";
import { SkillsTile } from "../src/components/SkillsTile";
import { Stepper } from "../src/components/Stepper";
import { TextArea } from "../src/components/TextArea";
import { TextLink } from "../src/components/TextLink";
import { TitleRow } from "../src/components/TitleRow";
import { ToDoCard } from "../src/components/ToDoCard";
import { ToDoRow } from "../src/components/ToDoRow";
import type { Examples } from "./example";
import { Held } from "./Held";

const longForm = "the long form of a session: the site keeps it for a photo and for a page without script";
const charts = "a chart: how the app draws them is not decided";
const gone = "the site does not use it any more";
const nothing = () => {};

const effort: EffortPillProps = { effort: "reserve", percent: 86 };
const backSquat = <MovementTile movement="Back squat" scheme="1 × 3" effort={effort} />;
const frontSquat = <MovementTile movement="Front squat" scheme="5 × 5" />;
const pullUp = <MovementTile movement="Pull-up" scheme="10" />;
const boxJump = <MovementTile movement="Box jump" scheme="12" />;

const weeks = (held: string) => <Gauge look="weeks" cells={[...held].map((x) => (x === "1" ? "done" : "empty"))} />;
const levels = (done: number) =>
  [1, 2, 3, 4, 5].map((level) => (level <= done ? ("done" as const) : ("empty" as const)));

const toStrengthen = { muscles: { hamstrings: 3, calves: 3, pecs: 3, glutes: 1 }, title: "À renforcer" } as const;

/** A round of a push and a pull. */
const round = (isCurrent: boolean, ...done: [boolean, boolean]) => ({
  isCurrent,
  sets: [
    { skillset: "pushing", isDone: done[0] },
    { skillset: "pulling", isDone: done[1] },
  ],
});
const correcting = (unit: string) => ({
  less: `Moins de ${unit}`,
  more: `Plus de ${unit}`,
  onLess: nothing,
  onMore: nothing,
});

export default {
  specimen: "app-components",
  leftOut: {
    "s-types": longForm,
    "s-fold 2": "replaced by the session card that leads to its page: SessionCard",
    "s-tiles": gone,
    "s-review-tile": gone,
    "s-goal": "the drawing of the skill tree comes with its screen",
  },
  examples: [
    {
      section: "s-run",
      without: {
        ".part-fold-actions": "RunChip leads to the run",
        ".run-steps-list": "a class of the stylesheet, used as it is",
        ".run-set > .muted": "the name of the movement is the one of the card",
      },
      render: () => (
        <>
          <RunTabs
            name="Parties"
            onOpen={nothing}
            tabs={[
              { short: "Éch.", name: "Échauffement", state: "done", done: true, changed: true, word: null },
              { short: "A", name: "Renfo A", state: "current", done: false, changed: false, word: "en cours" },
              { short: "B", name: "AMRAP B", state: "next", done: false, changed: false, word: "ensuite" },
            ]}
          />
          <ol className="run-list stack-sm">
            <li>
              <RunPartRow title="Renfo A" status="À faire" onOpen={nothing} />
            </li>
          </ol>
          <RunTime name="Temps écoulé sur la durée prévue" planned={{ share: 0.4, end: "Fin prévue à 19:12" }}>
            18:00/45:00
          </RunTime>
          <div className="run-head">
            <h3>Renfo A</h3>
            <RoundBubbles
              name="Tour 2 sur 3"
              rounds={[round(false, true, true), round(true, true, false), round(false, false, false)]}
            />
          </div>
          <div className="card stack-sm run-card">
            <p className="eyebrow">À toi</p>
            <p className="run-name">Planche</p>
            <p className="run-target">0:30</p>
            <p className="run-timer">1:30</p>
            <div className="stack-sm">
              <div className="run-set">
                <RunStepper value="10" unit="reps" changed {...correcting("reps")} />
                <RunStepper value="20" unit="kg" changed={false} {...correcting("kg")} />
                <LoadedBar side={[]} name="25 + 5 par côté" />
                <LoadedBar side={[25, 15, 2.5]} name="25 + 15 + 2,5 par côté" />
              </div>
            </div>
          </div>
          <div className="card stack-sm run-card">
            <p className="eyebrow">À toi</p>
            <p className="run-name">Box pike push-up</p>
            <RunVariant place="Variante 4 sur 7" back="Revenir à Push-up" onBack={nothing} />
            <p className="run-target">60 cm</p>
            <RunScale
              easier={{ text: "Plus facile", movement: "Pike push-up", onChoose: nothing }}
              harder={{ text: "Plus dur", movement: "Kipping handstand push-up", onChoose: nothing }}
            />
          </div>
          <RunNext title="Ensuite" name="Devil press" detail="12 reps · 20 kg" />
          <div className="actionbar-run stack-sm">
            <RunButtons
              main={{ text: "Série terminée", onPress: nothing }}
              fail={{ text: "Échec", onPress: nothing }}
            />
            <button type="button" className="btn btn-primary btn-block run-main">
              Passer le repos
            </button>
            <RunButtons
              controls={{
                undo: { text: "Série précédente", onPress: nothing },
                pause: { text: "Pause", paused: false, onPress: nothing },
                more: { text: "+ 15 s", disabled: true, onPress: nothing },
                skip: { text: "Passer la série", onPress: nothing },
              }}
            />
          </div>
          <button type="button" className="btn btn-timer-solid btn-block run-main">
            Lancer le chrono
          </button>
          <button type="button" className="btn btn-timer" aria-label="Reprendre">
            <Icon name="i-play" />
          </button>
        </>
      ),
    },
    {
      section: "s-mv",
      without: { "li > .mv-fold": longForm, "li > .mv-change": longForm, "li > .line-menu": longForm },
      render: () => (
        <ul className="list">
          <li className="mv-item has-die">
            <DieButton
              name="Changer au hasard le mouvement Barbell row"
              title="Au hasard"
              onRoll={() => {}}
              rolls={1}
            />
          </li>
        </ul>
      ),
    },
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
    {
      section: "s-renfo-type",
      render: () => (
        <ul className="card stack-sm">
          <SkillPrescription
            picture={<RenfoTypePictogram type="strength" skillset="inversion" />}
            skillset="inversion"
            skill="Strict handstand push-up"
            type="Force"
            count="5 × 5"
            note="· proposé"
          />
          <SkillPrescription
            picture={<RenfoTypePictogram type="base" skillset="pulling" />}
            skillset="pulling"
            skill="Ring row"
            type="Base"
            count="4 × 12"
          />
          <SkillPrescription
            picture={<RenfoTypePictogram type="transfer" skillset="pulling" />}
            skillset="pulling"
            skill="Strict pull-up"
            type="Transfert"
            note="· proposé"
          />
        </ul>
      ),
    },
    {
      section: "s-type-tiles",
      render: () => (
        <Held<RenfoType> start="transfer">
          {(type, set) => (
            <Picks look="three" skillset="pulling">
              {(
                [
                  ["base", "Base", "4 × 12", "charge modérée"],
                  ["strength", "Force", "5 × 5", "lourd"],
                  ["transfer", "Transfert", "Skill + charge", "le skill d’abord, puis charge"],
                ] as const
              ).map(([value, name, count, note]) => (
                <Pick
                  key={value}
                  oneOf="type"
                  name={name}
                  picture={<RenfoTypePictogram type={value} skillset="pulling" />}
                  count={count}
                  note={note}
                  checked={value === type}
                  onChange={() => set(value)}
                />
              ))}
            </Picks>
          )}
        </Held>
      ),
    },
    {
      section: "s-session-link",
      render: () => (
        <ul className="stack-sm">
          <SessionCard
            href="#s-session-link"
            title="Renfo"
            day="Mer. 16 déc. 2026"
            planned
            band={
              <ScoreBand>
                <RunChip href="#s-session-link" session="Renfo" day="mer. 16 déc." />
              </ScoreBand>
            }
          />
          <SessionCard
            href="#s-session-link"
            title="For Time"
            day="Sam. 12 déc. 2026"
            band={
              <ScoreBand scores={[{ part: "For Time", score: "18:05" }]}>
                <RateChip href="#s-session-link" session="For Time" day="sam. 12 déc." />
              </ScoreBand>
            }
          />
        </ul>
      ),
    },
    {
      section: "s-session-link",
      demo: 1,
      render: () => (
        <ul className="stack-sm">
          <DayHeading today>Aujourd'hui · jeu. 3 déc.</DayHeading>
          <SessionCard
            href="#s-session-link"
            title="Force 10′ + AMRAP 12′"
            day="Jeu. 3 déc. 2026"
            band={
              <ScoreBand scores={[{ part: "AMRAP 12′", score: "5t + 12" }]}>
                <RpeChip rpe={7} />
              </ScoreBand>
            }
          >
            <PartTiles title="Force">
              {backSquat}
              {frontSquat}
            </PartTiles>
            <PartTiles title="AMRAP 12′" lines={["Cap à 12 minutes"]}>
              {pullUp}
              {boxJump}
              {backSquat}
              {frontSquat}
              {pullUp}
            </PartTiles>
          </SessionCard>
          <DayHeading>Lundi 30 nov.</DayHeading>
          <SessionCard
            href="#s-session-link"
            title="AMRAP 12′"
            day="Lun. 30 nov. 2026"
            band={<ScoreBand scores={[{ part: "AMRAP 12′", score: "5t + 12" }]} />}
          >
            <PartTiles title="AMRAP 12′">
              {pullUp}
              {boxJump}
            </PartTiles>
          </SessionCard>
        </ul>
      ),
    },
    {
      section: "s-fold",
      demo: 3,
      render: () => (
        <>
          <ScoreBand
            scores={[
              { part: "For Time", score: "18:05" },
              { part: "AMRAP 8′", score: "7t + 3" },
            ]}
          >
            <RpeChip rpe={8} />
          </ScoreBand>
          <ScoreBand scores={[{ part: "Force 10′", score: ["Back squat 100 kg", "Clean & jerk 82,5 kg"] }]}>
            <RpeChip rpe={7} />
          </ScoreBand>
          <ScoreBand>
            <RpeChip rpe={5} />
          </ScoreBand>
        </>
      ),
    },
    {
      section: "s-parts",
      render: () => (
        <>
          <section className="card stack-sm" aria-label="Force">
            <PartHeading>Force</PartHeading>
            <LiftHead lift="Back squat" max="140 kg" />
            <SetLines
              sets={[
                {
                  id: "1",
                  text: (
                    <>
                      1 × 3 @ 120 kg <SetTag is="pr" />
                    </>
                  ),
                  effort,
                },
                {
                  id: "2",
                  text: (
                    <>
                      1 × 3 @ 125 kg <SetTag is="failed" />
                    </>
                  ),
                },
              ]}
            />
          </section>
          <section className="card stack-sm" aria-label="AMRAP 12′">
            <PartHeading>AMRAP 12′</PartHeading>
            <ul className="movement-lines">
              <MovementLine movement="Pull-up">10 Pull-up</MovementLine>
              <MovementLine
                movement="Thruster"
                effort={{ max: { max: "80 kg" }, pill: { effort: "reserve", percent: 50 } }}
              >
                12 Thruster – 40 kg
              </MovementLine>
              <MovementLine
                movement="Deadlift"
                effort={{
                  max: { max: "180 kg" },
                  sets: [
                    { id: "1", text: "21 × 100 kg", effort: { effort: "reserve", percent: 56 } },
                    { id: "2", text: "15 × 110 kg", effort: { effort: "reserve", percent: 61 } },
                  ],
                }}
              >
                21-15 Deadlift
              </MovementLine>
            </ul>
          </section>
        </>
      ),
    },
    {
      section: "s-picker",
      render: () => (
        <SkillsetPicker
          current="pulling"
          skillsets={[
            { skillset: "pulling", name: "Tirage", href: "#main", achieved: 9, total: 12 },
            { skillset: "pushing", name: "Poussée et anneaux", href: "#main", achieved: 2, total: 5 },
            { skillset: "inversion", name: "Inversion", href: "#main", achieved: 2, total: 7 },
            { skillset: "core", name: "Gainage", href: "#main", achieved: 3, total: 3 },
            { skillset: "legs", name: "Jambes", href: "#main", achieved: 1, total: 2 },
            { skillset: "rope", name: "Corde", href: "#main", achieved: 3, total: 5 },
            { skillset: "cardio", name: "Cardio", href: "#main", achieved: 1, total: 4 },
          ]}
        />
      ),
    },
    {
      section: "s-todo",
      render: () => (
        <>
          <Alert
            icon="i-offline"
            title="2 saisies à envoyer"
            role="status"
            action={
              <LinkButton small href="#main">
                Voir
              </LinkButton>
            }
          >
            <p className="small">Sur ton téléphone. Elles partiront avec du réseau.</p>
          </Alert>
          <div className="stack-sm">
            <ToDoRow title="À faire">
              <ToDoCard
                href="#main"
                title="Renfo + Force 20′"
                context="Prévue aujourd’hui"
                movements={{ names: "Back squat, Walking lunge, Arch hold", more: "+2" }}
                action={<RunChip href="#main" session="Renfo + Force 20′" day="mar. 22 déc. 2026" />}
              />
              <ToDoCard
                href="#main"
                title="AMRAP 14′"
                context="Hier · 9t + 12"
                action={<RateChip href="#main" session="AMRAP 14′" day="lun. 21 déc. 2026" />}
              />
              <ToDoCard
                href="#main"
                title="Fran"
                context="Prévue dim. 20 déc., à valider"
                action={
                  <LinkButton small icon="i-check" href="#main" name="Valider Fran, dim. 20 déc. 2026">
                    Valider
                  </LinkButton>
                }
              />
              <ToDoCard
                title="3 PR trouvés"
                context="Dans tes anciennes séances, plus lourds que ton PR."
                action={
                  <LinkButton small stretched icon="i-trophy" href="#main">
                    Voir les PR
                  </LinkButton>
                }
              />
            </ToDoRow>
            <ButtonRow>
              <LinkButton icon="i-plus" href="#main">
                Nouvelle séance
              </LinkButton>
            </ButtonRow>
          </div>
          <div className="stack-sm">
            <TitleRow>
              <h2>À faire</h2>
            </TitleRow>
            <p className="muted">Rien de prévu aujourd’hui.</p>
            <ButtonRow>
              <LinkButton look="primary" icon="i-plus" href="#main">
                Nouvelle séance
              </LinkButton>
            </ButtonRow>
          </div>
        </>
      ),
    },
    {
      section: "s-forme",
      without: { ".kpi-spark": charts },
      render: () => (
        <>
          <ul className="kpi-grid">
            <KpiTile
              href="#main"
              label="Séances"
              name="Séances : 1 sur 3 cette semaine, objectif tenu 6 semaines sur 8. Modifier l’objectif"
              value="1 / 3"
              note="6 sem. sur 8"
            >
              {weeks("11110110")}
            </KpiTile>
            <KpiTile
              href="#main"
              label="Charge 7 j"
              name="Charge des 7 derniers jours : 1 240 UA. Voir le détail"
              value="1 240"
              unit="UA"
              note="+18 % vs 4 sem."
              measure="load"
            />
            <KpiTile
              href="#main"
              label="VFC de nuit"
              name="VFC de nuit : −4 % sur 7 nuits. Voir le détail"
              value="−4 %"
              note="dans ta zone"
              measure="nights"
            />
            <KpiTile
              href="#main"
              label="Sommeil"
              name="Sommeil : 7 h 10 en moyenne sur 7 nuits. Voir le détail"
              value="7 h 10"
              note="moy. 7 nuits"
              measure="sleep"
            />
          </ul>
          <ul className="kpi-grid">
            <KpiTile
              href="#main"
              label="Séances"
              name="Séances : 3 sur 3 cette semaine, objectif atteint. Modifier l’objectif"
              value="3 / 3"
              reached="Atteint"
              note="7 sem. sur 8"
            >
              {weeks("11101111")}
            </KpiTile>
            <KpiTile
              href="#main"
              label="VFC de nuit"
              name="VFC de nuit : pas de valeur, zone dans 6 nuits. Voir le détail"
              value="—"
              note="Zone dans 6 nuits"
              measure="nights"
            />
          </ul>
        </>
      ),
    },
    {
      section: "s-progression",
      render: () => (
        <>
          <ul className="kpi-grid">
            <ForceTile
              href="#main"
              label="Force"
              name="Force : Back squat, 1RM de 105 kg, ≈ 110 kg possible, +5 %. Voir le lift"
              lift="Back squat"
              subject="Back squat · 1RM"
              value="105 → ≈ 110 kg"
              gain="+5 %"
              more={<TextLink href="#main">+ 2 autres PR à tenter</TextLink>}
              action={{ text: "Prévoir", href: "#main", name: "Prévoir une séance PR de Back squat" }}
            />
            <SkillsTile
              href="#main"
              label="Skills"
              name="Skills : 18 sur 34 acquis ; ensuite Strict pull-up, 3 reps sur 5. Voir l’arbre Tirage"
              value="18 / 34"
              next={{ skill: "Strict pull-up", skillset: "pulling", levels: levels(3) }}
              note="Tirage · 3/5 reps"
            />
            <MusclesTile
              href="#main"
              label="Muscles"
              name="Muscles. Voir le bilan musculaire"
              priority={toStrengthen}
              text="Ischio-jambiers, mollets"
              more="+1"
              note="Une suggestion, pas une mesure."
            />
          </ul>
          <ul className="kpi-grid">
            <ForceTile
              href="#main"
              label="Force"
              name="Force : ton 1RM de Deadlift, 140 kg, date de 7 mois. Voir le lift"
              lift="Deadlift"
              subject="Deadlift · 1RM · il y a 7 mois"
              value="140 kg"
              action={{ text: "Retester", href: "#main", name: "Prévoir un retest du 1RM de Deadlift" }}
            />
            <SkillsTile
              href="#main"
              label="Skills"
              name="Skills : 26 sur 34 acquis ; ensuite Ring muscle-up, 2 reps sur 5. Voir l’arbre Tirage"
              value="26 / 34"
              next={{ skill: "Ring muscle-up", skillset: "pulling", levels: levels(2) }}
              note="Tirage · 2/5 reps"
            />
            <MusclesTile
              href="#main"
              label="Muscles"
              name="Muscles. Voir le bilan musculaire"
              tag="Provisoire"
              priority={toStrengthen}
              text="Ischio-jambiers, mollets"
              more="+1"
              note="Une suggestion, pas une mesure. Sur 9 jours d’historique."
            />
          </ul>
          <ul className="kpi-grid">
            <ForceTile
              href="#main"
              label="Force"
              name="Force : aucun PR pour l’instant. Voir les PR"
              subject="Aucun PR pour l’instant"
              value="—"
              action={{ text: "Enregistrer un max", href: "#main" }}
            />
            <SkillsTile
              href="#main"
              label="Skills"
              name="Skills : aucun acquis ; pour commencer, Dead hang. Voir l’arbre Tirage"
              value="0 / 34"
              next={{ skill: "Dead hang", skillset: "pulling" }}
              note="Tirage · pour commencer"
            />
            <MusclesTile
              href="#main"
              label="Muscles"
              name="Muscles. Voir le bilan musculaire"
              text="Enregistre une première séance pour obtenir un bilan."
            />
          </ul>
        </>
      ),
    },
    {
      section: "s-mini",
      render: () => (
        <>
          <MiniTree
            skill={{ name: "Toes-to-bar", state: "achieved", skillset: "core" }}
            requires={[{ href: "#a", name: "Hanging knee raise", state: "achieved", skillset: "core" }]}
            leadsTo={[]}
          />
          <MiniTree
            skill={{ name: "Ring muscle-up", state: "locked", skillset: "pushing" }}
            requires={[
              { href: "#a", name: "Ring dip", state: "available", skillset: "pushing" },
              { href: "#b", name: "Chest-to-bar pull-up", state: "available", skillset: "pulling", from: "Tirage" },
            ]}
            leadsTo={[{ href: "#c", name: "Strict ring muscle-up", state: "locked", skillset: "pushing" }]}
          />
          <MiniTree
            skill={{ name: "Chest-to-bar pull-up", state: "available", skillset: "pulling" }}
            requires={[
              { href: "#a", name: "Kipping pull-up", state: "achieved", skillset: "pulling" },
              { href: "#b", name: "Single-leg box chest-to-bar pull-up", state: "achieved", skillset: "pulling" },
            ]}
            leadsTo={[
              { href: "#c", name: "Bar muscle-up", state: "locked", skillset: "pulling" },
              { href: "#d", name: "Ring muscle-up", state: "locked", skillset: "pushing", from: "Poussée et anneaux" },
            ]}
          />
          <MoreFields summary="Autre date ou une note">
            <DateField label="Date" value="2026-12-04" onChange={nothing} />
            <TextArea label="Note" value="" onChange={nothing} />
            <Button look="primary" block icon="i-check">
              Marquer comme acquis
            </Button>
          </MoreFields>
        </>
      ),
    },
    {
      section: "s-netbar",
      without: { ".outbox-notice": "Alert, with the arrow; its class only sets it apart from the page" },
      render: () => (
        <>
          <NetBar
            kind="off"
            title="Hors ligne"
            notes={[
              "Consultation seule.",
              <span key="since">
                Données du <time>13 déc., 14:02</time>
              </span>,
            ]}
          />
          <NetBar kind="warn" title="Reconnecte-toi" />
          <NetBar kind="sync" title="1 saisie à envoyer" />
          <ul className="stack-sm">
            <PendingCard title="Nouveau max" state="En attente" actions={<Button small>Réessayer</Button>} />
          </ul>
          <NetBar kind="on" title="De retour en ligne" />
        </>
      ),
    },
    {
      section: "s-rpe",
      without: { ".rpe-ask": gone },
      render: () => (
        <Held<Rpe | null> start={6}>{(value, set) => <RpeField value={value} onChange={set} clearable />}</Held>
      ),
    },
  ],
} satisfies Examples;
