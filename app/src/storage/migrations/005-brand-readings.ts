/**
 * Where the reading of each brand is (src/readings/): one row a brand, "polar" or "withings". It is no entry of the
 * athlete's, but of the logbook that the data went to: a backup holds it, and goes on from there.
 */
export const brandReadings: readonly string[] = [
  `create table brand_readings (
  id text not null primary key,
  cursor text,
  read_at text check (read_at is strftime('%Y-%m-%dT%H:%M:%fZ', read_at)),
  missed_from text check (missed_from is date(missed_from)),
  missed_to text check (missed_to is date(missed_to)),
  check ((missed_from is null) = (missed_to is null))
) strict`,
];
