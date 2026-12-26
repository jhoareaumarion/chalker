import { timeZone } from "../clock";
import type { BrandWarning } from "../reminders/list";
import { frenchDay } from "../rules/french";
import { type ReadBrand, readingLimit } from "../rules/reading-limit";
import type { Database } from "../storage/database";
import { brandReadings } from "../storage/tables";
import connectionsFr from "../texts/connections.fr.json";
import { reader } from "../texts/texts";

const texts = reader(connectionsFr);

/**
 * What the phone says once after three weeks without a reading, the app closed or not (7 of connecter-appli-ecrans.html).
 * It is planned anew after each one, and goes when the athlete disconnects the brand: its row does too.
 */
export async function readingWarnings(data: Database): Promise<readonly BrandWarning[]> {
  return (await data.all(brandReadings)).flatMap(({ id, readAt }) => {
    const limit = readingLimit(id as ReadBrand, readAt, timeZone());
    if (!limit) return [];
    return [
      {
        brand: id,
        on: limit.warnOn,
        title: texts("Warning.Title", frenchDay(limit.before, "d MMM yyyy")),
        text: texts(`${id}.Warning` as "polar.Warning"),
        address: `/profile/apps/${id}`,
      },
    ];
  });
}
