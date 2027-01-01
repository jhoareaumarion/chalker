import { newAthlete } from "../../src/rules/athlete";
import type { BodyWeight } from "../../src/rules/body-weight";
import type { Booking } from "../../src/rules/bookings";
import { Decimal } from "../../src/rules/decimal";
import type { Night } from "../../src/rules/night";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session, SessionPart } from "../../src/rules/session";
import type { Workout } from "../../src/rules/workout";
import { type Change, type Database, remove, save } from "../../src/storage/database";
import {
  ATHLETE_ID,
  achievements,
  athletes,
  type BrandReading,
  bodyWeights,
  bookings,
  brandReadings,
  dismissals,
  movements,
  nights,
  records,
  type SiteCopy,
  type SiteSwitch,
  sessionDrafts,
  sessionFeelings,
  sessions,
  siteCopies,
  siteSwitches,
  type WearableRecord,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { CREATED, movement, movements as seeded, sessions as sessionsByForm } from "../comparison/made-up";

// Made-up rows for every table, the same at each run.

let made = 0;
const id = () => `row-${String(++made).padStart(4, "0")}`;

/** The cases number their ids from 1 each: here they live in one database. */
function withIds(part: SessionPart): SessionPart {
  const lines = part.movements.map((set) => ({
    ...set,
    id: id(),
    // One line in max, in a unit that the comparison cases do not have (ADR 0071).
    ...(part.type === "emom" && set.restSeconds === null && { maxUnit: "cal" as const }),
    quantities: set.quantities.map((quantity) => ({ ...quantity, id: id() })),
  }));
  // The site always has a load and a duration: here the first set has no load, and the sets a rest (ADR 0078).
  const more =
    part.type === "strength"
      ? {
          sets: part.sets.map((set) => ({ ...set, id: id(), ...(set.position === 0 && { loadKg: null }) })),
          ...(part.capSeconds !== null && { setRestSeconds: 90 }),
        }
      : {};
  return { ...part, ...more, id: id(), movements: lines };
}

/** A session of every form, by its name. */
export const allSessions: ReadonlyMap<string, Session> = new Map(
  [...sessionsByForm].map(([name, session]) => [
    name,
    {
      ...session,
      id: id(),
      parts: session.parts.map(withIds),
      // The site keeps neither the reps in reserve (#1369) nor an adjustment (#1366): the comparison cases have none.
      plannedSets: session.plannedSets.map((set, i) => ({ ...set, id: id(), ...(i < 2 && { repsInReserve: i * 5 }) })),
      ...(!session.isPlanned && session.plannedSets.length > 0 && { adjustment: "lighten" as const }),
    },
  ]),
);

const [first, second] = [...allSessions.values()] as [Session, Session];

export const record: RepMaxRecord = {
  id: id(),
  movementId: movement("Back squat").id,
  sessionId: first.id,
  reps: 3,
  loadKg: Decimal.of("102.5"),
  performedOn: first.performedOn,
  note: "Sans ceinture 💪",
  notifiedAt: null,
  createdAt: CREATED,
  updatedAt: CREATED,
};

export const workout: Workout = {
  id: id(),
  provider: "polar",
  sourceId: "exercise-1",
  sport: "strength_training",
  startsAt: "2026-12-10T17:30:00.000Z",
  endsAt: "2026-12-10T18:30:00.000Z",
  durationSeconds: 3540,
  averageHeartRate: 131,
  maximumHeartRate: 178,
  distanceMeters: null,
  zoneSeconds: [600, 900, 1200, 600, 240],
  zoneLowerLimits: [95, 114, 133, 152, 171],
  zoneUpperLimits: [114, 133, 152, 171, 190],
  heartRate: [90, null, 104],
  heartRateSource: "chest",
  device: null,
  sessionId: first.id,
  dismissedSessionId: null,
};

const night: Night = {
  id: id(),
  provider: "polar",
  wakeDate: "2026-12-11",
  sourceIds: ["night-1", "night-2"],
  startsAt: "2026-12-10T22:04:00.000Z",
  endsAt: "2026-12-11T05:58:00.000Z",
  durationSeconds: 27000,
  meanRmssd: 48.123456789012344,
  meanHeartRate: 51,
};

export const weight: BodyWeight = {
  id: id(),
  weightKg: Decimal.of("74.2"),
  source: null,
  sourceAt: null,
  fatMassKg: null,
  muscleMassKg: null,
  measuredOn: "2026-12-10",
  measuredAt: null,
  createdAt: CREATED,
  updatedAt: CREATED,
};

const received = { ...weight, source: "withings", measuredAt: "07:12:09" };

const wearableRecord: WearableRecord = {
  id: id(),
  provider: "polar",
  kind: "workout",
  sourceId: "exercise-1",
  startsAt: workout.startsAt,
  fetchedAt: "2026-12-10T19:00:00.000Z",
  data: '{"sport":"STRENGTH_TRAINING","samples":"90,91,null"}',
};

/** The rows of each kind that has one table, with and without what is optional. */
export const rows = {
  records: [record, { ...record, id: id(), sessionId: null, reps: 1, note: null, notifiedAt: CREATED }],
  dismissals: [
    { id: id(), movementId: movement("Snatch").id, reps: 5, estimateKg: Decimal.of("62.5"), createdAt: CREATED },
  ],
  achievements: [
    {
      id: id(),
      skillKey: "pull-up",
      level: 3,
      achievedOn: "2026-11-30",
      note: "L’élastique, « fini »\nEnfin.",
      createdAt: CREATED,
      updatedAt: CREATED,
    },
  ],
  bodyWeights: [
    weight,
    {
      ...received,
      id: id(),
      sourceAt: "2026-12-10T06:12:09.000Z",
      weightKg: Decimal.of("74.18"),
      fatMassKg: Decimal.of("11.07"),
      muscleMassKg: Decimal.of("59.9"),
    },
    { ...received, id: id(), sourceAt: "2026-12-11T06:12:09.000Z", measuredOn: "2026-12-11", weightKg: null },
  ],
  wearableRecords: [wearableRecord],
  workouts: [
    workout,
    {
      ...workout,
      id: id(),
      provider: "garmin",
      startsAt: "2026-12-12T08:00:00.000Z",
      endsAt: "2026-12-12T08:00:00.000Z",
      zoneSeconds: null,
      zoneLowerLimits: null,
      zoneUpperLimits: null,
      heartRate: null,
      heartRateSource: null,
      device: "Forerunner 265",
      distanceMeters: 5012,
      sessionId: null,
      dismissedSessionId: second.id,
    },
  ],
  nights: [night, { ...night, id: id(), provider: "garmin", sourceIds: [], meanRmssd: null, meanHeartRate: null }],
} as const;

export const athlete = {
  ...newAthlete(),
  skillsetOrder: ["core", "pulling"],
  defaultDumbbellKg: Decimal.of("17.5"),
  weeklyTarget: 4,
  sex: "women",
  heightCm: 168,
  showsWeightWithPrs: false,
  polarSensor: "wrist",
} as const;

/** The movements that the rows name, and one that the athlete added. */
const named = [
  ...new Set(
    [...allSessions.values()]
      .flatMap((s) => [
        ...s.plannedSets,
        ...s.parts.flatMap((p) => [...p.movements, ...(p.type === "strength" ? p.sets : [])]),
      ])
      .map((set) => set.movementId),
  ),
  ...[...rows.records, ...rows.dismissals].map((row) => row.movementId),
];

export const someMovements = [
  ...[...seeded.values()].filter((m) => named.includes(m.id)),
  {
    ...movement("Back squat"),
    id: id(),
    name: "Tirage du mercredi",
    nameKey: "tirage du mercredi",
    isLift: false,
    createdByAthleteId: ATHLETE_ID,
    completedAt: CREATED,
  },
];

export const siteCopy: SiteCopy = {
  copiedAt: CREATED,
  figures: { sessions: 2, records: 2, prs: 2, skills: 1, totalKg: "1234.5", addedMovements: 1, watch: 4 },
  differences: [{ area: "prs", site: "3", here: "2", unit: null, missing: ["Power clean, 3RM"], changed: [] }],
};

export const siteSwitch: SiteSwitch = {
  copy: "made-up-copy",
  exportedAt: "2026-12-23T17:03:58.000Z",
  copiedAt: siteCopy.copiedAt,
  figures: siteCopy.figures,
  kept: "phone",
  leftOut: [{ table: "sessions", id: "left-out", at: "2026-12-20T10:00:00.000Z" }],
  first: false,
  backupId: "made-up-backup",
  backupReceivedAt: "2026-12-23T17:20:00.000Z",
  askedAt: "2026-12-23T17:21:00.000Z",
  switchedAt: "2026-12-23T17:21:01.000Z",
  deletionFrom: "2027-01-22",
};

export const brandReading: BrandReading = {
  id: "polar",
  cursor: "1797100000",
  readAt: "2026-12-10T19:00:00.000Z",
  missedFrom: "2026-10-20",
  missedTo: "2026-11-12",
};

export const someBookings: readonly Booking[] = [
  {
    id: "1",
    name: "Open Gym - Mezzanine",
    day: "2026-12-31",
    startsAt: "08:30:00",
    endsAt: "10:00:00",
    notGoing: true,
  },
  { id: "108", name: "WOD", day: "2026-12-28", startsAt: "18:30:00", endsAt: "19:30:00", notGoing: false },
];

const removed = { ...weight, id: id(), measuredOn: "2026-12-01" };

/** What a logbook held before there was a switch (version 7). */
const logbookOf = (logged: readonly Session[]): readonly Change[] => [
  save(athletes, athlete),
  ...someMovements.map((row) => save(movements, row)),
  ...logged.map((row) => save(sessions, row)),
  save(sessionFeelings, { id: first.id, fatigue: 4, soreness: 2, ratedAt: CREATED }),
  // 0 is an answer, and a question left out is none.
  save(sessionFeelings, { id: second.id, fatigue: 0, soreness: null, ratedAt: CREATED }),
  ...rows.records.map((row) => save(records, row)),
  ...rows.dismissals.map((row) => save(dismissals, row)),
  ...rows.achievements.map((row) => save(achievements, row)),
  ...rows.bodyWeights.map((row) => save(bodyWeights, row)),
  ...rows.wearableRecords.map((row) => save(wearableRecords, row)),
  ...rows.workouts.map((row) => save(workouts, row)),
  ...rows.nights.map((row) => save(nights, row)),
  save(sessionDrafts, { id: "new", content: '{"parts":[]}' }),
  save(siteCopies, siteCopy),
  save(brandReadings, brandReading),
  ...someBookings.map((row) => save(bookings, row)),
  save(bodyWeights, removed),
  remove(bodyWeights, removed.id),
];

export const withoutSwitch = logbookOf([...allSessions.values()]);

/** The same before a set could have no load and a Force part a rest (version 11). */
export const withEveryLoad = logbookOf(
  [...allSessions.values()].map((session) => ({
    ...session,
    parts: session.parts.map((part) => {
      if (part.type !== "strength") return part;
      const { setRestSeconds: _, ...timed } = part;
      return { ...timed, sets: part.sets.map((set) => ({ ...set, loadKg: set.loadKg ?? Decimal.of("42.5") })) };
    }),
  })),
);

/** What fills every table, a deletion included. */
export const everything: readonly Change[] = [...withoutSwitch, save(siteSwitches, siteSwitch)];

export const fill = (database: Database) => database.write(...everything);
