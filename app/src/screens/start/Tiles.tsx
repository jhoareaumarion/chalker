import { type ReactNode, useLayoutEffect, useRef } from "react";
import { texts as backupTexts } from "../../backup/words";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Card } from "../../components/Card";
import { Gauge } from "../../components/Gauge";
import { Icon } from "../../components/Icon";
import { IconButton } from "../../components/IconButton";
import { LiftPictogram } from "../../components/LiftPictogram";
import { MuscleMap } from "../../components/MuscleMap";
import { Row } from "../../components/Row";
import { Tag } from "../../components/Tag";
import { useBack } from "../../navigation";
import { startTexts as texts } from "./words";

// The tiles that present Chalker (arrivee.html): each shows a piece of the app, which nothing can be pressed in.

/** A part of the session shown as an example. */
const part = (tag: string, score: string) => (
  <li>
    <Tag>{tag}</Tag> <span className="parts-summary-score">{score}</span>
  </li>
);

const log = (
  <Card gap="sm">
    <p className="item-title">{texts("Log.Demo.Day")}</p>
    <ul className="parts-summary">
      {part(texts("Log.Demo.Force"), texts("Log.Demo.Force.Score"))}
      {part(texts("Log.Demo.ForTime"), texts("Log.Demo.ForTime.Score"))}
      {part(texts("Log.Demo.Amrap"), texts("Log.Demo.Amrap.Score"))}
    </ul>
  </Card>
);

const run = (
  // Card takes no class, and the look of a run comes from one.
  <div className="card stack-sm run-card arr-run">
    <p className="eyebrow">{texts("Run.Demo.Rest")}</p>
    <p className="run-timer">{texts("Run.Demo.Time")}</p>
    <p className="muted">{texts("Run.Demo.Next")}</p>
    <p className="run-target">{texts("Run.Demo.Target")}</p>
  </div>
);

const progress = (
  <ul className="kpi-grid arr-progress">
    <li className="card kpi prog-force">
      <p className="kpi-label">
        <span>{texts("Progress.Demo.Force")}</span>
      </p>
      <div className="prog-force-body">
        <LiftPictogram lift={texts("Progress.Demo.Lift")} />
        <div className="prog-force-main">
          <p className="kpi-sub small muted">{texts("Progress.Demo.Lift.Max")}</p>
          <p className="kpi-value num">
            {texts("Progress.Demo.Load")} <span className="prog-gain">{texts("Progress.Demo.Gain")}</span>
          </p>
        </div>
      </div>
    </li>
    <li className="card kpi family-pulling">
      <p className="kpi-label">
        <span>{texts("Progress.Demo.Skills")}</span>
      </p>
      <p className="kpi-value num">{texts("Progress.Demo.Skills.Count")}</p>
      <p className="prog-next-skill">
        <span aria-hidden="true">{"→"}</span> {texts("Progress.Demo.Skills.Next")}
      </p>
      <Gauge look="skill" cells={["done", "done", "done", "empty", "empty"]} />
      <p className="kpi-sub small muted num">{texts("Progress.Demo.Skills.Note")}</p>
    </li>
    <li className="card kpi">
      <p className="kpi-label">
        <span>{texts("Progress.Demo.Muscles")}</span>
      </p>
      <MuscleMap muscles={{ hamstrings: 3, calves: 3, pecs: 3, glutes: 1 }} palette="priority" size="tile" />
      <p className="kpi-sub small muted">{texts("Progress.Demo.Muscles.Title")}</p>
      <p className="prog-names">
        {texts("Progress.Demo.Muscles.Names")} <span className="muted">{texts("Progress.Demo.Muscles.More")}</span>
      </p>
    </li>
  </ul>
);

const logbook = (
  <ul className="list card-flat">
    <Row title={texts("Data.Demo.Logbook")} note={texts("Data.Demo.Where")} end={<Icon name="i-lock" />} />
    <Row title={backupTexts("Backups")} note={backupTexts("Row.Off")} end={<Tag>{texts("Data.Demo.Optional")}</Tag>} />
  </ul>
);

/** In the order they are shown; the last one says where the data is, and « Passer » stops there. */
const TILES: readonly { title: string; text: string; said: string; shown: ReactNode }[] = [
  { title: texts("Log.Title"), text: texts("Log.Text"), said: texts("Log.Demo"), shown: log },
  { title: texts("Run.Title"), text: texts("Run.Text"), said: texts("Run.Demo"), shown: run },
  { title: texts("Progress.Title"), text: texts("Progress.Text"), said: texts("Progress.Demo"), shown: progress },
  { title: texts("Data.Title"), text: texts("Data.Text"), said: texts("Data.Demo"), shown: logbook },
];

export interface TilesProps {
  /** A message above them: that everything was erased. */
  said?: string | undefined;
  /** The one on screen, from 0. */
  tile: number;
  onTile: (tile: number) => void;
  /** After the last one. */
  onDone: () => void;
}

/** One tile at a time, swiped or with the buttons. */
export function Tiles({ said, tile, onTile, onDone }: TilesProps) {
  const row = useRef<HTMLUListElement>(null);
  const next = useRef<HTMLButtonElement>(null);
  const at = Math.min(Math.max(tile, 0), TILES.length - 1);
  const last = at === TILES.length - 1;

  // Where it was left, also when the width of the screen changes: the row keeps a number of pixels, not a tile.
  const first = useRef(at);
  useLayoutEffect(() => {
    const element = row.current;
    if (element) element.scrollLeft = first.current * element.clientWidth;
  }, []);

  function show(to: number, jump = false) {
    const element = row.current;
    if (!element) return;
    const calm = jump || matchMedia("(prefers-reduced-motion: reduce)").matches;
    // Its button goes away: the focus stays on the screen.
    if (to === 0) next.current?.focus();
    element.scrollTo({ left: to * element.clientWidth, behavior: calm ? "auto" : "smooth" });
  }

  useBack(at > 0, () => show(at - 1));

  return (
    <div className="stack">
      <h1 className="visually-hidden">{texts("Arrival")}</h1>
      {said && (
        <Alert kind="success" role="status">
          {said}
        </Alert>
      )}
      <div className="arr-top">
        <Gauge cells={TILES.map((_, index) => (index <= at ? "done" : "empty"))} />
        <span className="small muted num">{texts("Tiles.Count", String(at + 1), String(TILES.length))}</span>
        {!last && (
          <Button
            look="ghost"
            small
            onClick={() => {
              show(TILES.length - 1, true);
              onTile(TILES.length - 1);
              row.current?.focus({ preventScroll: true });
            }}
          >
            {texts("Tiles.Skip")}
          </Button>
        )}
      </div>
      <ul
        ref={row}
        className="arr-tiles"
        // biome-ignore lint/a11y/noNoninteractiveTabindex: it scrolls, and the keyboard has to reach it.
        tabIndex={0}
        aria-label={texts("Tiles", String(TILES.length))}
        onScroll={({ currentTarget: { scrollLeft, clientWidth } }) => {
          const seen = Math.round(scrollLeft / clientWidth);
          if (clientWidth > 0 && seen !== at) onTile(seen);
        }}
      >
        {TILES.map(({ title, text, said, shown }) => (
          <li key={title} className="arr-tile">
            <h2>{title}</h2>
            <p>{text}</p>
            <div className="arr-demo" role="img" aria-label={said}>
              {shown}
            </div>
          </li>
        ))}
      </ul>
      <ActionBar>
        <div className="arr-nav">
          {at > 0 && <IconButton icon="i-back" name={texts("Tiles.Previous")} onClick={() => show(at - 1)} />}
          <Button ref={next} look="primary" onClick={() => (last ? onDone() : show(at + 1))}>
            {texts(last ? "Tiles.Start" : "Tiles.Next")} <Icon name="i-chevron" />
          </Button>
        </div>
      </ActionBar>
    </div>
  );
}
