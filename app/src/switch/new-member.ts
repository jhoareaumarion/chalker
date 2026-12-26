import { HomelabError } from "../account/homelab";
import type { Posted, PostTo } from "../account/phone";
import { jsonIn, type Site, siteIn } from "./site";

/**
 * Someone of the club who has never opened the site is no athlete there, and none of their backups would be taken (16b of
 * passer-a-l-appli-ecrans.html). Call it once they are signed in, when they turn the backups on themselves, and for no
 * other reason: an account that was reset on the site would come back without its logbook.
 *
 * False when the site did not make them an athlete. Without an answer to the first question, the backups go on: they say
 * themselves what is wrong.
 */
export async function welcomeNewMember(
  where: { ask(): Promise<Site | null>; told(site: Site): void },
  post: (to: PostTo, value: unknown) => Promise<Posted>,
  cameFromTheSite: () => Promise<boolean>,
): Promise<boolean> {
  try {
    await where.ask();
    return true;
  } catch (error) {
    if (!(error instanceof HomelabError) || error.problem !== "unknown-athlete") return true;
  }
  if (await cameFromTheSite()) return true;
  try {
    const { status, body } = await post("athlete", {});
    const site = siteIn(jsonIn(body));
    if (status !== 200 || !site) return false;
    where.told(site);
    return true;
  } catch {
    return false;
  }
}
