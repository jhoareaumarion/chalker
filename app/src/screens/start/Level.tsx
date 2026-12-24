import { useEffect, useRef } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { BACK } from "../../navigation";
import type { Sex } from "../../rules/sex";
import { SEXES } from "./draft";
import { startTexts as texts } from "./words";

export interface LevelProps {
  sex: Sex | null;
  onSex: (sex: Sex) => void;
  /** « Continuer » was pressed without it, this many times. */
  missed: number;
  /** What was given of each, or nothing. */
  skills: string | null;
  maxes: string | null;
  onSkills: () => void;
  onMaxes: () => void;
  busy: boolean;
  onContinue: () => void;
}

/** « Ton point de départ »: the sex, then two rows to open or to leave. */
export function Level(props: LevelProps) {
  const { sex, onSex, missed, skills, maxes, onSkills, onMaxes, busy, onContinue } = props;
  const asked = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (missed > 0) asked.current?.querySelector("input")?.focus();
  }, [missed]);
  return (
    <div className="stack">
      <BackTitle href={BACK} title={texts("Level.Title")} />
      <div ref={asked}>
        <SegmentedChoice
          label={texts("Level.Sex")}
          hint={texts("Level.Sex.Hint")}
          error={missed > 0 && !sex ? texts("Level.Sex.Required") : undefined}
          options={SEXES.map((value) => ({ value, text: texts(`Level.Sex.${value}`) }))}
          value={sex}
          onChange={onSex}
        />
      </div>
      <div className="stack-sm">
        <p className="label" id="arr-level">
          {texts("Level.Optional")} <span className="optional">{texts("Level.Optional.Mark")}</span>
        </p>
        <ul className="list card-flat" aria-labelledby="arr-level">
          <OpenRow title={texts("Level.Skills")} given={skills} onOpen={onSkills} />
          <OpenRow title={texts("Level.Maxes")} given={maxes} onOpen={onMaxes} />
        </ul>
        <p className="muted small">{texts("Level.Later")}</p>
      </div>
      <ActionBar>
        <Button look="primary" busy={busy} onClick={onContinue}>
          {texts("Level.Continue")} <Icon name="i-chevron" />
        </Button>
      </ActionBar>
    </div>
  );
}

/** A row that opens a part of this screen: a button, where Row is a link. */
function OpenRow({ title, given, onOpen }: { title: string; given: string | null; onOpen: () => void }) {
  return (
    <li>
      <button type="button" className="row arr-row" onClick={onOpen}>
        <span className="row-main">
          <span className="row-title">{title}</span>
          <br />
          <span className="muted small">{given ?? texts("Level.Add")}</span>
        </span>
        <span className="row-end">
          <Icon name="i-chevron" />
        </span>
      </button>
    </li>
  );
}
