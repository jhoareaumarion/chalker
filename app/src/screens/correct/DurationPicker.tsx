import { DurationWheel } from "../../components/DurationWheel";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { SESSION_CORRECT_MAX_MINUTES, SESSION_CORRECT_MIN_MINUTES } from "../../rules/session-correct";
import { correctTexts } from "./words";

/** `Usual` of Duration.cshtml.cs. */
const USUAL = [30, 45, 60, 75, 90];

/** The duration of a whole session, in minutes: the usual ones in one tap, the wheel for any other. */
export function DurationPicker({ minutes, onChange }: { minutes: number; onChange: (minutes: number) => void }) {
  return (
    <div className="stack-sm">
      <p className="hint">{correctTexts("Duration.Hint")}</p>
      <SegmentedChoice
        label={correctTexts("Duration.Legend")}
        look="tiles"
        options={USUAL.map((each) => ({ value: String(each), text: String(each) }))}
        value={USUAL.includes(minutes) ? String(minutes) : null}
        onChange={(chosen) => onChange(Number(chosen))}
      />
      <DurationWheel
        name={correctTexts("Duration.Legend")}
        minutesName={correctTexts("Duration.Wheel")}
        value={minutes * 60}
        onChange={(seconds) => onChange(seconds / 60)}
        least={SESSION_CORRECT_MIN_MINUTES * 60}
        most={SESSION_CORRECT_MAX_MINUTES * 60}
      />
    </div>
  );
}
