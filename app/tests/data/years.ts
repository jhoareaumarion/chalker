import { catalogues } from "../../src/catalogues";
import { newAthlete } from "../../src/rules/athlete";
import { automaticPrsApply } from "../../src/rules/automatic-prs";
import type { BodyWeight } from "../../src/rules/body-weight";
import { addDays, type Day, dayNumber, mondayOf } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { localTime } from "../../src/rules/local-time";
import { type Movement, movementKeyOf } from "../../src/rules/movement";
import type { Night } from "../../src/rules/night";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { PlannedSet, Session, SessionPart } from "../../src/rules/session";
import type { SkillAchievement } from "../../src/rules/skill-achievement";
import { skillFull } from "../../src/rules/skill-catalogue";
import type { Workout } from "../../src/rules/workout";
import { type Change, type Database, save } from "../../src/storage/database";
import {
  ATHLETE_ID,
  achievements,
  athletes,
  bodyWeights,
  dismissals,
  movements,
  nights,
  records,
  sessions,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import {
  accessory,
  amrap,
  emom,
  forTime,
  freeForm,
  line,
  newId,
  quantity,
  record,
  rest,
  restLine,
  session,
  set,
  strength,
  movements as theirs,
} from "../comparison/made-up";

// The training of an athlete who does not exist, over several years: for the browser tests, `npm run dev`, the
// screenshots and the measures. Never in the built app (e2e/build.spec.ts). Three or four sessions a week with every
// kind of part, plans, records, skills, weights, and the workouts and nights of a watch.

export interface Years {
  /** The last day of the training: the plans come after it. */
  readonly today: Day;
  /** 3 when nothing is given. */
  readonly years?: number;
}

/** Fills a new database. The same day gives the same data, ids included. */
export async function fillYears(database: Database, { today, years = 3 }: Years): Promise<void> {
  const start = mondayOf(addDays(today, -Math.round(365.25 * years)));
  await database.addSeed(catalogues.movements, catalogues.aliases, at(start, "08:00:00"));
  const mine = inThisDatabase([...(await database.movements()).values()]);
  const training = trainingOf(start, today);
  const dismissal = {
    id: newId(),
    movementId: idOf("Snatch"),
    reps: 5,
    estimateKg: Decimal.of(60),
    createdAt: at(today, "06:00:00"),
  };
  const rows: Change[] = [
    save(athletes, { ...newAthlete(), weeklyTarget: 3, sex: "men", heightCm: 178 }),
    ...addedMovements(today).map((row) => save(movements, mine(row))),
    ...training.sessions.map((row) => save(sessions, mine(row))),
    ...training.records.map((row) => save(records, mine(row))),
    ...training.workouts.flatMap((row) => [save(workouts, mine(row)), save(wearableRecords, mine(received(row)))]),
    ...nightsOf(addDays(start, WATCH_AFTER), today).map((row) => save(nights, mine(row))),
    ...bodyWeightsOf(start, today).map((row) => save(bodyWeights, mine(row))),
    ...achievementsOf(start, today).map((row) => save(achievements, mine(row))),
    save(dismissals, mine(dismissal)),
  ];
  // Not all at once: on a phone, each transaction crosses the bridge as one text.
  for (let i = 0; i < rows.length; i += 100) await database.write(...rows.slice(i, i + 100));
}

/** The athlete has a watch after the first year. */
const WATCH_AFTER = 365;

/** A number from 0 to 1, always the same for a purpose and a day. */
function die(purpose: string, day: Day | number): number {
  let hash = 2166136261;
  for (const letter of `${purpose} ${day}`) hash = Math.imul(hash ^ letter.charCodeAt(0), 16777619);
  hash = Math.imul(hash ^ (hash >>> 15), 2246822507);
  hash = Math.imul(hash ^ (hash >>> 13), 3266489909);
  return ((hash ^ (hash >>> 16)) >>> 0) / 2 ** 32;
}

/** A whole number from `least` to `most`. */
const between = (least: number, most: number, purpose: string, day: Day) =>
  least + Math.floor(die(purpose, day) * (most - least + 1));

/** The instant of a time in France, where this athlete lives. */
function at(day: Day, time: string): string {
  const [summer, winter] = [2, 1].map((hours) => new Date(Date.parse(`${day}T${time}Z`) - hours * 3_600_000)) as [
    Date,
    Date,
  ];
  return (localTime(summer, "Europe/Paris").time === time ? summer : winter).toISOString();
}

const later = (instant: string, seconds: number) => new Date(Date.parse(instant) + seconds * 1000).toISOString();

const byKey = new Map([...theirs.values()].map((m) => [m.nameKey, m]));

function idOf(name: string): string {
  const found = byKey.get(movementKeyOf(name));
  if (!found) throw new Error(`${name} is not in the seed`);
  return found.id;
}

/** The builders of the comparison name the movements of the C#, and their ids depend on what was made before. */
function inThisDatabase(own: readonly Movement[]) {
  const ids = new Map<string, string>();
  for (const { id, nameKey } of own) {
    const their = byKey.get(nameKey);
    if (their) ids.set(their.id, id);
  }
  let made = 0;
  const replaced = (value: unknown): unknown => {
    if (typeof value === "string") {
      if (/^made-\d+$/.test(value) && !ids.has(value)) ids.set(value, `year-${String(++made).padStart(6, "0")}`);
      return ids.get(value) ?? value;
    }
    if (Array.isArray(value)) return value.map(replaced);
    if (typeof value !== "object" || value === null || value instanceof Decimal) return value;
    return Object.fromEntries(Object.entries(value).map(([key, held]) => [key, replaced(held)]));
  };
  return <T>(row: T) => replaced(row) as T;
}

/** The best single of each lift on the first day; it grows by a quarter, fast then slowly. */
const FIRST_MAX = {
  "Back squat": 105,
  "Front squat": 88,
  Deadlift: 130,
  "Bench press": 76,
  "Strict press": 48,
  "Push press": 62,
  "Clean and jerk": 72,
  Snatch: 54,
  "Power clean": 70,
} as const;
type Lift = keyof typeof FIRST_MAX;
/** The best single of a lift on a day. */
type Max = (lift: Lift, day: Day) => number;

const MONDAYS: readonly Lift[] = ["Back squat", "Strict press", "Deadlift", "Clean and jerk", "Bench press"];
const FRIDAYS: readonly Lift[] = ["Front squat", "Push press", "Snatch", "Power clean"];

/** To the nearest 2.5 kg. */
const plates = (kg: number) => String(Math.round(kg / 2.5) * 2.5);

function trainingOf(start: Day, today: Day) {
  const max: Max = (lift, day) =>
    FIRST_MAX[lift] * (1.25 - 0.25 * Math.exp((dayNumber(start) - dayNumber(day)) / 400)) * (isBest(day) ? 1.05 : 1);
  // Last week holds a single, heavier than ever: a record to offer, whatever the day.
  const isBest = (monday: Day) => monday === addDays(mondayOf(today), -7);
  const all: Session[] = [];
  for (let week = 0, monday = start; monday <= addDays(today, 7); week++, monday = addDays(monday, 7)) {
    const recent = monday >= addDays(today, -28);
    // Two weeks in August, and a few others.
    if (!recent && (/-08-(0|1[0-4])/.test(monday) || die("holiday", monday) < 0.05)) continue;
    const days: readonly (readonly [Day, string, SessionPart[]])[] = [
      [monday, "18:30:00", mondayParts(isBest(monday) ? week - (week % 6) + 5 : week, monday, max)],
      [addDays(monday, 2), "12:15:00", wednesdayParts(week, addDays(monday, 2))],
      [addDays(monday, 4), "18:30:00", fridayParts(week, addDays(monday, 4), max)],
      [addDays(monday, 5), "10:00:00", saturdayParts(week, addDays(monday, 5))],
    ];
    for (const [day, time, parts] of days) {
      if (!recent && time === "10:00:00" && die("missed", day) < 0.45) continue;
      // The day is not over: its session is to come.
      all.push(day < today ? doneOf(day, time, parts, day >= addDays(today, -1)) : planOf(day, time, parts));
    }
  }
  if (!all.some((s) => s.performedOn === today)) all.push(planOf(today, "19:00:00", mondayParts(1, today, max)));
  // One is forgotten.
  const past = addDays(today, -6);
  all.push(planOf(past, "07:15:00", wednesdayParts(3, past)));

  const byHand = [
    record("Back squat", 1, plates(max("Back squat", start)), addDays(start, 2)),
    record("Overhead squat", 3, 45, addDays(start, 30), { note: "Barre haute, sans chaussures" }),
  ].map((r) => ({ ...r, createdAt: at(r.performedOn, "20:00:00"), updatedAt: at(r.performedOn, "20:00:00") }));
  const lifts = new Set([...theirs.values()].filter((m) => m.isLift).map((m) => m.id));
  const beaten: RepMaxRecord[] = [...byHand];
  const watched: Workout[] = [];
  for (const s of all) {
    if (s.isPlanned) continue;
    // Those of the last two weeks are still offered.
    if (s.performedOn < addDays(today, -14)) {
      beaten.push(...automaticPrsApply(s, beaten, s.createdAt, lifts, newId).added);
    }
    // Those of the last days are still proposed.
    if (s.performedOn > addDays(start, WATCH_AFTER) && die("watch", s.performedOn) < 0.85) {
      watched.push(workoutOf(s, s.performedOn < addDays(today, -3)));
    }
  }
  for (let day = addDays(start, WATCH_AFTER + 3); day < today; day = addDays(day, 14)) watched.push(runOf(day));
  return { sessions: all, records: beaten, workouts: watched };
}

const NOTES = [
  "Bonnes sensations.",
  "Fatigué, nuit courte.",
  "Genou sensible à l’échauffement.\nMieux ensuite.",
  null,
  null,
  null,
  null,
] as const;

function doneOf(day: Day, time: string, parts: readonly SessionPart[], recent: boolean): Session {
  const saved = later(at(day, time), 5400);
  const timed = die("timed", day);
  return session(day, parts, {
    performedAt: time,
    notes: NOTES[between(0, NOTES.length - 1, "note", day)] ?? null,
    rpe: recent || die("rated", day) < 0.12 ? null : between(5, 9, "rpe", day),
    ...(timed < 0.75 && {
      durationSeconds: between(45, 80, "duration", day) * 60,
      durationSource: timed < 0.4 ? "run" : "typed",
    }),
    createdAt: saved,
    updatedAt: saved,
    plannedSets: timed < 0.3 ? plannedSetsOf(parts) : [],
  });
}

/** Without the scores. */
function planOf(day: Day, time: string, parts: readonly SessionPart[]): Session {
  const made = at(addDays(day, -8), "21:00:00");
  return session(day, parts.map(unscored), { performedAt: time, isPlanned: true, createdAt: made, updatedAt: made });
}

function unscored(part: SessionPart): SessionPart {
  if (part.type === "amrap") return { ...part, rounds: null, extraReps: null, lastRoundReps: null };
  if (part.type === "for_time") {
    return { ...part, outcome: null, timeSeconds: null, repsMissing: null, repsAtCap: null };
  }
  if (part.type === "emom") return { ...part, totalReps: null };
  return part.type === "strength" ? { ...part, sets: part.sets.map((s) => ({ ...s, failed: false })) } : part;
}

const plannedSetsOf = (parts: readonly SessionPart[]): PlannedSet[] =>
  parts
    .flatMap((part) => (part.type === "strength" ? part.sets : []))
    .map(({ movementId, reps, loadKg, isWarmup }, position) => ({
      id: newId(),
      position,
      movementId,
      reps,
      loadKg,
      pair: false,
      seconds: null,
      heldSeconds: null,
      isWarmup,
    }));

const kg = (load: number, pair = false) => quantity("kg", String(load), pair);

/** The sets of a day, in a cycle of six weeks: fives, threes, then a single. */
function force(lift: Lift, week: number, day: Day, max: Max): SessionPart {
  const best = max(lift, day);
  const cycle = week % 6;
  const load = (percent: number) => plates((best * percent) / 100);
  const warmups = [40, 55, 70].map((percent) => set(lift, 5, load(percent), { isWarmup: true }));
  if (cycle === 5) {
    const failed = die("failed", day) < 0.5 ? [set(lift, 1, plates(best + 2.5), { failed: true })] : [];
    return strength([...warmups, ...[85, 92, 100].map((percent) => set(lift, 1, load(percent))), ...failed], {
      capSeconds: 1500,
      note: "Une minute de repos en plus entre les essais.",
    });
  }
  const [count, reps, percent] = cycle < 3 ? [5, 5, 74 + cycle * 3] : [4, 3, 83 + (cycle - 3) * 4];
  return strength([
    ...warmups,
    ...Array.from({ length: count }, () => set(lift, reps, load(percent), { prescribedPercent: percent })),
  ]);
}

/** The lift of a cycle, one after the other. */
const inCycle = (lifts: readonly Lift[], week: number): Lift =>
  lifts[Math.floor(week / 6) % lifts.length] ?? "Back squat";

function mondayParts(week: number, day: Day, max: Max): SessionPart[] {
  const extraReps = between(0, 14, "extra", day);
  const cindy = amrap(1200, [line("Pull-up", [5]), line("Push-up", [10]), line("Air squat", [15])], {
    rounds: between(13, 19, "rounds", day),
    extraReps,
    benchmarkKey: "cindy",
    benchmarkVersion: "rx",
  });
  const other = amrap(
    between(8, 14, "minutes", day) * 60,
    [
      line("Wall ball", [12], [kg(9)]),
      line("American kettlebell swing", [15], [kg(24)]),
      line("Row erg", [null], [quantity("cal", 12)]),
    ],
    { rounds: between(4, 7, "rounds", day), extraReps },
  );
  return [force(inCycle(MONDAYS, week), week, day, max), rest(300), week % 8 === 3 ? cindy : other];
}

function wednesdayParts(week: number, day: Day): SessionPart[] {
  const bells = 15 + 2.5 * Math.min(3, Math.floor(week / 26));
  const warmup = accessory([line("Band pull-apart", [15]), line("Scap pull-up", [8]), line("Dead bug", [10])], {
    isWarmup: true,
    times: 2,
  });
  const renfo = accessory([
    line("DB Row", [12, 12, 12, 10], [kg(bells + 5)]),
    restLine(90, 90, 90, 90),
    line("DB Bulgarian split squat", [10, 10, 10], [kg(bells, true)]),
    line("Plank", [null, null, null], [quantity("second", 45)]),
  ]);
  const inTurn = { intervalSeconds: 60 };
  const every = emom(
    60,
    between(4, 6, "turns", day) * 3,
    [
      line("Toes-to-bar", [10], [], inTurn),
      line("Box jump over", [12], [quantity("cm", 60)], inTurn),
      line("Echo bike", [null], [quantity("cal", 14)], inTurn),
    ],
    { totalReps: between(140, 200, "reps", day) },
  );
  return week % 3 === 0 ? [warmup, renfo] : [warmup, every, rest(180), renfo];
}

function fridayParts(week: number, day: Day, max: Max): SessionPart[] {
  const capped = { outcome: "capped", repsMissing: between(5, 40, "missing", day) } as const;
  const isCapped = die("capped", day) < 0.25;
  const finished = (least: number, most: number) =>
    ({ outcome: "finished", timeSeconds: between(least, most, "time", day) }) as const;
  const fran = forTime(720, [line("Thruster", [21, 15, 9], [kg(43)]), line("Pull-up", [21, 15, 9])], {
    ...(isCapped ? capped : finished(230, 520)),
    benchmarkKey: "fran",
    benchmarkVersion: "rx",
  });
  const other = forTime(
    900,
    [
      line("Run", [null], [quantity("m", 400)]),
      line("Power clean", [12], [kg(50)]),
      line("Burpee over the bar", [15]),
      line("Double under", [50]),
    ],
    { ...(isCapped ? capped : finished(480, 880)), blockRounds: [3] },
  );
  return [force(inCycle(FRIDAYS, week), week + 2, day, max), week % 9 === 4 ? fran : other];
}

function saturdayParts(week: number, day: Day): SessionPart[] {
  if (week % 4 === 0) {
    const text = "En équipe de 2, 30 min :\n2000 m rameur\n100 wall balls\n80 toes-to-bar\n60 devil press";
    return [{ ...freeForm(text), sourceKind: "image", sourceText: text }];
  }
  const skills = accessory([
    line("Strict pull-up", [5, 5, 4, 4]),
    line("Ring dip", [6, 6, 5]),
    line("L-sit", [null, null], [quantity("second", 20)]),
  ]);
  const buyIn = amrap(
    900,
    [
      line("Ski erg", [null], [quantity("m", 1000)], { isBuyIn: true }),
      line("Devil press", [8], [kg(15, true)]),
      line("Handstand walk", [null], [quantity("m", 10)]),
    ],
    { rounds: between(3, 6, "rounds", day), extraReps: between(0, 7, "extra", day) },
  );
  return [skills, buyIn];
}

const LOWER = [95, 114, 133, 152, 171];
const UPPER = [114, 133, 152, 171, 190];

/** With a heart rate every 5 seconds. */
function measured(startsAt: string, durationSeconds: number, day: Day) {
  const heartRate = Array.from({ length: Math.floor(durationSeconds / 5) }, (_, i) => {
    const effort = Math.sin((Math.PI * i * 5) / durationSeconds) * 62 + Math.sin(i / 14) * 14;
    const roll = die(startsAt, i);
    return roll < 0.01 ? null : Math.round(98 + effort + roll * 5);
  });
  const known = heartRate.filter((rate) => rate !== null);
  return {
    id: newId(),
    provider: "polar",
    startsAt,
    endsAt: later(startsAt, durationSeconds),
    durationSeconds,
    averageHeartRate: Math.round(known.reduce((sum, rate) => sum + rate, 0) / known.length),
    maximumHeartRate: Math.max(...known),
    zoneSeconds: LOWER.map((lower, i) => 5 * known.filter((rate) => rate >= lower && rate < (UPPER[i] ?? 0)).length),
    zoneLowerLimits: LOWER,
    zoneUpperLimits: UPPER,
    heartRate,
    heartRateSource: die("strap", day) < 0.7 ? "chest" : "wrist",
    device: null,
    dismissedSessionId: null,
  } as const;
}

function workoutOf(s: Session, linked: boolean): Workout {
  const day = s.performedOn;
  const startsAt = later(at(day, s.performedAt), between(-4, 6, "late", day) * 60);
  return {
    ...measured(startsAt, between(48, 75, "watched", day) * 60, day),
    sourceId: `exercise-${day}`,
    sport: "strength_training",
    distanceMeters: null,
    sessionId: linked ? s.id : null,
  };
}

const runOf = (day: Day): Workout => ({
  ...measured(at(day, "07:30:00"), between(28, 50, "run", day) * 60, day),
  sourceId: `run-${day}`,
  sport: "running",
  distanceMeters: between(5000, 9000, "distance", day),
  sessionId: null,
});

/** What the watch sent, from which the workout was made. */
const received = ({ provider, sourceId, startsAt, endsAt, sport, heartRate }: Workout) => ({
  id: newId(),
  provider,
  kind: "workout",
  sourceId,
  startsAt,
  fetchedAt: later(endsAt, 600),
  data: JSON.stringify({ sport, samples: heartRate }),
});

function nightsOf(first: Day, today: Day): Night[] {
  const all: Night[] = [];
  for (let day = first; day <= today; day = addDays(day, 1)) {
    if (day < addDays(today, -60) && die("without watch", day) < 0.08) continue;
    const startsAt = at(addDays(day, -1), `22:${between(10, 59, "bed", day)}:00`);
    const durationSeconds = between(375, 510, "sleep", day) * 60;
    all.push({
      id: newId(),
      provider: "polar",
      wakeDate: day,
      sourceIds: [`night-${day}`],
      startsAt,
      endsAt: later(startsAt, durationSeconds + 1500),
      durationSeconds,
      meanRmssd: 52 + 16 * (die("hrv", day) - 0.5) + 6 * Math.sin(dayNumber(day) / 20),
      meanHeartRate: between(47, 55, "night", day),
    });
  }
  return all;
}

/** Typed every Monday, then from scales every other day. */
function bodyWeightsOf(start: Day, today: Day): BodyWeight[] {
  const all: BodyWeight[] = [];
  for (let i = 0, day = start; day <= today; i++, day = addDays(day, 1)) {
    const scales = i > 500;
    if (i % (scales ? 2 : 7) !== 0) continue;
    const weight = 81.5 - 3 * Math.sin(i / 260) + (die("weight", day) - 0.5) * 0.9;
    const instant = at(day, "07:05:00");
    all.push({
      id: newId(),
      weightKg: Decimal.of(weight.toFixed(1)),
      source: scales ? "withings" : null,
      sourceAt: scales ? instant : null,
      fatMassKg: scales ? Decimal.of((weight * (0.165 - i / 60_000)).toFixed(2)) : null,
      muscleMassKg: scales ? Decimal.of((weight * 0.79).toFixed(2)) : null,
      measuredOn: day,
      measuredAt: scales ? "07:05:00" : null,
      createdAt: instant,
      updatedAt: instant,
    });
  }
  return all;
}

/** Two skills in five, from the bottom of each tree; one in four of them is not at its goal yet. */
function achievementsOf(start: Day, today: Day): SkillAchievement[] {
  const days = dayNumber(today) - dayNumber(start);
  return catalogues.skills.skillsets.flatMap(({ skills }) =>
    skills.slice(0, Math.ceil(skills.length * 0.4)).map((skill, i) => {
      const [key, goal] = [skill.key, skillFull(skill)];
      const achievedOn = addDays(today, -Math.floor(die(key, i) * days));
      const instant = at(achievedOn, "20:00:00");
      return {
        id: newId(),
        skillKey: key,
        level: i % 4 === 3 ? Math.max(1, Math.floor(goal / 2)) : goal,
        achievedOn,
        note: i === 1 ? "Enfin sans élastique." : null,
        createdAt: instant,
        updatedAt: instant,
      };
    }),
  );
}

/** One that the athlete added, and one that the seed completed since, which the home page tells. */
function addedMovements(today: Day): Movement[] {
  const added = {
    isLift: false,
    createdByAthleteId: ATHLETE_ID,
    createdAt: at(addDays(today, -40), "19:00:00"),
    completedAt: null,
    completionNotifiedAt: null,
    completionSeenAt: null,
  };
  const named = (name: string) => ({ name, nameKey: movementKeyOf(name) });
  return [
    { ...added, ...named("Tirage au sangle"), id: newId() },
    { ...added, ...named("DB Snatch"), id: idOf("DB Snatch"), completedAt: at(addDays(today, -2), "06:00:00") },
  ];
}
