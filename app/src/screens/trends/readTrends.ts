import { watchGave } from "../../data/watch";
import { addDays, type Day } from "../../rules/days";
import { NIGHT_BANDS_BASELINE_NIGHTS, NIGHT_BANDS_RECENT_NIGHTS } from "../../rules/night-bands";
import { trendsPageOf } from "../../rules/trend-queries";
import { trendsFirstDay } from "../../rules/trends";
import type { Database } from "../../storage/database";
import { nights, sessions, workouts } from "../../storage/tables";

/** What « Tendances » shows on this day, in the zone of the phone: the period of its charts, whatever the history. */
export async function readTrends(data: Database, today: Day, zone: string) {
  const first = trendsFirstDay(today);
  const recent = await data.all(sessions, "is_planned = 0 and performed_on >= ?", first);
  // The mean counts from the first session ever.
  const oldest = await data.all(
    sessions,
    "is_planned = 0 and performed_on = (select min(performed_on) from sessions where is_planned = 0)",
  );
  const linked = await data.all(workouts, "session_id in (select id from sessions where performed_on >= ?)", first);
  const watch = await watchGave(data);
  // The first day of the chart reads the nights before it.
  const since = addDays(first, -(NIGHT_BANDS_RECENT_NIGHTS + NIGHT_BANDS_BASELINE_NIGHTS));
  const slept = watch ? await data.all(nights, "wake_date > ? and wake_date <= ?", since, today) : [];
  const done = [...recent, ...oldest.filter((s) => s.performedOn < first)];
  return { today, ...trendsPageOf(done, linked, slept, today, zone, watch) };
}
