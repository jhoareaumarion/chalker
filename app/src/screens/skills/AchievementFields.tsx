import { DateField } from "../../components/DateField";
import { TextArea } from "../../components/TextArea";
import type { Day } from "../../rules/days";
import { SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH, type SkillAchievementError } from "../../rules/skill-achievement";
import { fieldErrors } from "./fields";
import { skillPageTexts as texts } from "./texts";

export interface AchievementFieldsProps {
  date: string;
  note: string;
  today: Day;
  errors: readonly SkillAchievementError[];
  onDate: (date: string) => void;
  onNote: (note: string) => void;
}

/** The date and the note, on the page of a skill and on the page that changes them. */
export function AchievementFields({ date, note, today, errors, onDate, onNote }: AchievementFieldsProps) {
  const said = fieldErrors(errors);
  return (
    <>
      <DateField
        label={texts("Field.Date")}
        hint={texts("Field.Date.Hint")}
        error={said.date}
        value={date}
        onChange={onDate}
        max={today}
      />
      <TextArea
        label={texts("Field.Note")}
        optional
        error={said.note}
        value={note}
        onChange={onNote}
        rows={2}
        maxLength={SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH}
      />
    </>
  );
}
