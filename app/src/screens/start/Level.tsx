import { useEffect, useRef } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { Icon } from "../../components/Icon";
import { Row } from "../../components/Row";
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
      <div className="stack-sm arr-rows">
        <p className="label" id="arr-level">
          {texts("Level.Optional")} <span className="optional">{texts("Level.Optional.Mark")}</span>
        </p>
        <ul className="list card-flat" aria-labelledby="arr-level">
          <Row
            start={<Icon name="i-skills" />}
            title={texts("Level.Skills")}
            note={skills ?? texts("Level.Add")}
            onClick={onSkills}
          />
          <Row
            start={<Icon name="i-prs" />}
            title={texts("Level.Maxes")}
            note={maxes ?? texts("Level.Add")}
            onClick={onMaxes}
          />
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
