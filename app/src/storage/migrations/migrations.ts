import { tables } from "./001-tables";
import { sessionDrafts } from "./002-session-drafts";
import { siteCopies } from "./003-site-copies";
import { sessionFeelings } from "./004-session-feelings";
import { brandReadings } from "./005-brand-readings";
import { maxUnit } from "./006-max-unit";
import { bookings } from "./007-bookings";
import { siteSwitches } from "./008-site-switches";
import { sessionAdjustment } from "./009-session-adjustment";
import { repsInReserve } from "./010-reps-in-reserve";
import { forceLoads } from "./011-force-loads";

/**
 * The statements that make each version of the database, the first one from nothing. The version is the place in this
 * list, from 1. One that is published is never changed again: docs/how-to/write-a-migration-of-the-app.md.
 */
export const migrations: readonly (readonly string[])[] = [
  tables,
  sessionDrafts,
  siteCopies,
  sessionFeelings,
  brandReadings,
  maxUnit,
  bookings,
  siteSwitches,
  sessionAdjustment,
  repsInReserve,
  forceLoads,
];
