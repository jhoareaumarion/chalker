import type { Day } from "../../src/rules/days";
import type { Database } from "../../src/storage/database";

/** Fills a database with the made-up training of several years, up to `today` and planned after it. Always the same. */
export async function fillYears(_database: Database, _options: { today: Day; years?: number }): Promise<void> {
  // Being written (#1200).
}
