import { openInPlace } from "../../navigation";
import type { SkillAchievementError } from "../../rules/skill-achievement";
import { skillPageTexts as texts } from "./texts";

/** What the forms of a skill say of their date and note (_AchievementFields.cshtml). */
export function fieldErrors(errors: readonly SkillAchievementError[]) {
  return {
    date: errors.includes("dateRequired")
      ? texts("Error.DateRequired")
      : errors.includes("dateInFuture")
        ? texts("Error.DateInFuture")
        : undefined,
    note: errors.includes("noteTooLong") ? texts("Error.NoteTooLong") : undefined,
  };
}

/** After a change: the page of the skill, fresh, and back does not return to the form that was sent. */
export function openSkill(key: string) {
  const address = `/skills/${key}`;
  openInPlace((at) => at === address || at === `${address}/edit` || at === `${address}/remove`, address);
}
