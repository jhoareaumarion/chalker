import { DURATION_LEAST, DURATION_MOST, DURATION_USUAL } from "../../src/rules/duration";
import { SESSION_INPUT_MAX_COUNT } from "../../src/rules/session-fields";
import * as input from "../../src/rules/session-input";
import * as session from "../../src/rules/session-rules";
import { compare } from "../comparison/compare";

const limits: Record<string, unknown> = {
  session: {
    notesMaxLength: session.SESSION_NOTES_MAX_LENGTH,
    minRpe: session.SESSION_MIN_RPE,
    maxRpe: session.SESSION_MAX_RPE,
    maxDurationSeconds: session.SESSION_MAX_DURATION_SECONDS,
  },
  input: {
    maxDurationSeconds: input.SESSION_INPUT_MAX_DURATION_SECONDS,
    maxParts: input.SESSION_INPUT_MAX_PARTS,
    maxTimeSeconds: input.SESSION_INPUT_MAX_TIME_SECONDS,
    maxCount: SESSION_INPUT_MAX_COUNT,
  },
  lines: {
    minIntervalSeconds: session.PART_MOVEMENT_MIN_INTERVAL_SECONDS,
    maxIntervalSeconds: session.PART_MOVEMENT_MAX_INTERVAL_SECONDS,
    minRestSeconds: session.PART_MOVEMENT_MIN_REST_SECONDS,
    maxRestSeconds: session.PART_MOVEMENT_MAX_REST_SECONDS,
    noteMaxLength: session.STRENGTH_PART_NOTE_MAX_LENGTH,
    minPercent: session.STRENGTH_SET_MIN_PERCENT,
    maxPercent: session.STRENGTH_SET_MAX_PERCENT,
  },
  duration: { least: DURATION_LEAST, most: DURATION_MOST, usual: DURATION_USUAL },
  reminders: { delay: session.SESSION_REMINDER_DELAY_MS, expiry: session.SESSION_REMINDER_EXPIRY_MS },
};

compare("session-limits", ({ of }: { of: string }) => limits[of]);
