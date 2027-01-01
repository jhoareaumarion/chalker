const columns = `id, part_id, position, movement_id, reps, load_kg, is_warmup, pr_declined, failed, reps_in_reserve,
    prescribed_percent, changed_at`;

/**
 * A Force part entered by its max (#1387, ADR 0078): a set may have no load, for one that is not noted, and the part may
 * be timed by the rest between its sets, `cap_seconds` then being estimated. SQLite cannot take a `not null` off a column,
 * so `strength_sets` is made again, its rows in the same order. Every set saved before keeps its load.
 */
export const forceLoads: readonly string[] = [
  `create table strength_sets_now (
  id text not null primary key,
  part_id text not null references session_parts (id) on delete cascade,
  position integer not null,
  movement_id text not null references movements (id) on delete restrict,
  reps integer not null,
  load_kg text,
  is_warmup integer not null check (is_warmup in (0, 1)),
  pr_declined integer not null check (pr_declined in (0, 1)),
  failed integer not null check (failed in (0, 1)),
  reps_in_reserve integer,
  prescribed_percent integer,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (part_id, position),
  constraint ck_strength_sets_position check (position between 0 and 19),
  constraint ck_strength_sets_reps check (reps between 1 and 100),
  constraint ck_strength_sets_load check (load_kg is null or cast(load_kg as real) between 0 and 500),
  constraint ck_strength_sets_reps_in_reserve check (reps_in_reserve between 0 and 5),
  constraint ck_strength_sets_prescribed_percent check (prescribed_percent between 1 and 150)
) strict`,
  `insert into strength_sets_now (${columns})
    select ${columns} from strength_sets order by rowid`,
  "drop table strength_sets",
  "alter table strength_sets_now rename to strength_sets",
  "create index ix_strength_sets_movement on strength_sets (movement_id)",
  `alter table session_parts add column set_rest_seconds integer constraint ck_session_parts_set_rest check (
    set_rest_seconds is null or (type = 'strength' and set_rest_seconds between 5 and 1800))`,
];
