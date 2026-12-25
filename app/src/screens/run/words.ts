import { nightPrepHours } from "../../rules/night-prep";
import runPage from "../../texts/runPage.fr.json";
import { reader } from "../../texts/texts";

/** The texts of the pages of a run, by the keys of the site; those that its rules write are in run.fr.json. */
export const texts = reader(runPage);

/** A duration of sleep, « 7h30 ». */
export function hoursText(seconds: number): string {
  const { hours, minutes } = nightPrepHours(seconds);
  return texts("Prep.Hours", String(hours), String(minutes).padStart(2, "0"));
}

const SPORT = "Watch.Sport.";
const isNamed = (key: string): key is Extract<keyof typeof runPage, `${typeof SPORT}${string}`> =>
  Object.hasOwn(runPage, key);

/** The sport of a workout, as the site names it. */
export function sportName(sport: string): string {
  const key = `${SPORT}${sport}`;
  return texts(isNamed(key) ? key : "Watch.Sport.other");
}
