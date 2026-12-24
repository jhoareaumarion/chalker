import { classes } from "./classes";

export interface RunTab {
  /** Its letter, or « Éch. ». */
  short: string;
  /** « Force A, en cours, À faire · ajustée », for a screen reader. */
  name: string;
  state: "current" | "done" | "next" | "started" | "todo";
  done: boolean;
  changed: boolean;
  /** The word under its letter, when neither done nor changed: a mark says these. */
  word: string | null;
}

export interface RunTabsProps {
  /** « Parties ». */
  name: string;
  tabs: readonly RunTab[];
  onOpen: (part: number) => void;
}

/** The parts of a run, in a row: where each one stands, and the way to another. */
export function RunTabs({ name, tabs, onOpen }: RunTabsProps) {
  return (
    <nav aria-label={name}>
      <ol className="run-parts">
        {tabs.map((tab, i) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two warm-ups have the same name, and none moves.
          <li key={i}>
            {i > 0 && (
              <span className="run-sep" aria-hidden="true">
                {"»"}
              </span>
            )}
            <button
              type="button"
              className={classes("run-part", tab.state, tab.changed && "changed")}
              aria-label={tab.name}
              aria-current={tab.state === "current" ? "step" : undefined}
              onClick={() => onOpen(i)}
            >
              <strong>{tab.short}</strong>
              <span>{`${tab.done ? "✓" : ""}${tab.changed ? "±" : ""}` || (tab.word ?? "\u00a0")}</span>
            </button>
          </li>
        ))}
      </ol>
    </nav>
  );
}
