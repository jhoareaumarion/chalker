/**
 * The fatigue and the soreness that the athlete rates before a session (#1256, ADR 0070): one row at most by session,
 * whose id is its own. A question left out is null, never 0.
 */
export const sessionFeelings: readonly string[] = [
  `create table session_feelings (
  id text not null primary key references sessions (id) on delete cascade,
  fatigue integer,
  soreness integer,
  rated_at text not null check (rated_at is strftime('%Y-%m-%dT%H:%M:%fZ', rated_at)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_session_feelings_fatigue check (fatigue between 0 and 10),
  constraint ck_session_feelings_soreness check (soreness between 0 and 6),
  constraint ck_session_feelings_answered check (fatigue is not null or soreness is not null)
) strict`,
];
