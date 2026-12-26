import type { ReadBrand } from "../rules/reading-limit";

// What the readers need of the outside: `askBrand` of src/connections/ (#1126). The phone keeps the tokens, adds them, and
// registers the athlete at Polar before the first request: none of it comes here.

/** What came back, whatever the status: an error of the brand is an answer. */
export interface BrandAnswer {
  readonly status: number;
  /** The text of the body, "" without one. */
  readonly body: string;
}

/**
 * Asks a brand for the data of the athlete: `path` from the root of its API, "/v3/exercises", and the `fields` of the
 * query for Polar, of the form for Withings. It rejects when there is no answer: no network, or no access to ask with. The reading then stops, and
 * gives the error back as it is (`Reading.cause`): what it means is the affair of who made it.
 */
export type AskBrand = (
  brand: ReadBrand,
  path: string,
  fields?: Readonly<Record<string, string>>,
) => Promise<BrandAnswer>;

/** Why a reading did not reach its end. Everything received before is kept, and the next one goes on. */
export type Stopped =
  /** `AskBrand` rejected. */
  | "unanswered"
  /** The brand does not take the access (401). */
  | "refused"
  /** The brand gives only a part: the person has not accepted everything there (403). */
  | "partial"
  /** Asked too often (429). */
  | "tooMany"
  /** Any other answer that is not a success. */
  | "unavailable"
  /** A success that is not what the documentation says. */
  | "malformed"
  /** The logbook was erased, or another one put in place, meanwhile: nothing goes in it. */
  | "replaced";

/** Ends a reading. */
export class ReadingStopped extends Error {
  readonly why: Stopped;

  constructor(why: Stopped, cause?: unknown) {
    super(`The reading stopped: ${why}`, { cause });
    this.why = why;
  }
}
