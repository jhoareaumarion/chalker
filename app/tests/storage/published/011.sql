CREATE TABLE athletes (
  id text not null primary key,
  skillset_order text check (json_valid(skillset_order)),
  default_box_cm text not null,
  default_dumbbell_kg text not null,
  default_kettlebell_kg text not null,
  countdown_seconds integer not null,
  part_rest_seconds integer not null,
  weekly_target integer,
  bar_kg integer not null,
  sex text,
  height_cm integer,
  shows_weight_with_prs integer not null check (shows_weight_with_prs in (0, 1)),
  polar_sensor text,
  garmin_sensor text,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_athletes_sex check (sex in ('women', 'men')),
  constraint ck_athletes_weekly_target check (weekly_target between 1 and 7),
  constraint ck_athletes_polar_sensor check (polar_sensor in ('chest', 'wrist')),
  constraint ck_athletes_garmin_sensor check (garmin_sensor in ('chest', 'wrist')),
  constraint ck_athletes_height check (height_cm between 100 and 250),
  constraint ck_athletes_default_box check (default_box_cm in ('50', '60', '75')),
  constraint ck_athletes_default_dumbbell check (default_dumbbell_kg in ('10', '12.5', '15', '17.5', '20', '22.5')),
  constraint ck_athletes_default_kettlebell check (default_kettlebell_kg in ('4', '8', '12', '16', '20', '24', '32'))
) strict;
CREATE TABLE body_weights (
  id text not null primary key,
  weight_kg text,
  source text,
  source_at text check (source_at is strftime('%Y-%m-%dT%H:%M:%fZ', source_at)),
  fat_mass_kg text,
  muscle_mass_kg text,
  measured_on text check (measured_on is date(measured_on)) not null,
  measured_at text check (measured_at is strftime('%H:%M:%S', measured_at)),
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  updated_at text check (updated_at is strftime('%Y-%m-%dT%H:%M:%fZ', updated_at)) not null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (source, source_at),
  constraint ck_body_weights_weight check (cast(weight_kg as real) between 20 and 300),
  constraint ck_body_weights_fat_mass check (cast(fat_mass_kg as real) between 0 and 300),
  constraint ck_body_weights_muscle_mass check (cast(muscle_mass_kg as real) between 0 and 300),
  constraint ck_body_weights_source check (source in ('withings')),
  constraint ck_body_weights_typed check (source is not null
    or (weight_kg is not null and source_at is null and fat_mass_kg is null and muscle_mass_kg is null)),
  constraint ck_body_weights_received check (source is null or source_at is not null),
  constraint ck_body_weights_deleted check (
    weight_kg is not null or (fat_mass_kg is null and muscle_mass_kg is null))
) strict;
CREATE TABLE bookings (
  id text not null primary key,
  name text not null,
  day text not null check (day is date(day)),
  starts_at text not null check (starts_at is time(starts_at)),
  ends_at text not null check (ends_at is time(ends_at)),
  not_going integer not null check (not_going in (0, 1)),
  constraint ck_bookings_times check (ends_at >= starts_at)
) strict;
CREATE TABLE brand_readings (
  id text not null primary key,
  cursor text,
  read_at text check (read_at is strftime('%Y-%m-%dT%H:%M:%fZ', read_at)),
  missed_from text check (missed_from is date(missed_from)),
  missed_to text check (missed_to is date(missed_to)),
  check ((missed_from is null) = (missed_to is null))
) strict;
CREATE TABLE deletions (
  table_name text not null,
  row_id text not null,
  deleted_at text not null,
  primary key (table_name, row_id)
) strict;
CREATE TABLE movements (
  id text not null primary key,
  name text not null,
  name_key text not null unique,
  is_lift integer not null check (is_lift in (0, 1)),
  created_by_athlete_id text,
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  completed_at text check (completed_at is strftime('%Y-%m-%dT%H:%M:%fZ', completed_at)),
  completion_notified_at text check (completion_notified_at is strftime('%Y-%m-%dT%H:%M:%fZ', completion_notified_at)),
  completion_seen_at text check (completion_seen_at is strftime('%Y-%m-%dT%H:%M:%fZ', completion_seen_at)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_movements_name_length check (length(trim(name)) between 2 and 60)
) strict;
CREATE TABLE nights (
  id text not null primary key,
  provider text not null,
  wake_date text check (wake_date is date(wake_date)) not null,
  source_ids text not null check (json_valid(source_ids)),
  starts_at text check (starts_at is strftime('%Y-%m-%dT%H:%M:%fZ', starts_at)) not null,
  ends_at text check (ends_at is strftime('%Y-%m-%dT%H:%M:%fZ', ends_at)) not null,
  duration_seconds integer not null,
  mean_rmssd real,
  mean_heart_rate real,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (provider, wake_date),
  constraint ck_nights_provider check (provider in ('polar', 'garmin')),
  constraint ck_nights_times check (duration_seconds >= 0 and ends_at >= starts_at)
) strict;
CREATE TABLE part_movement_quantities (
  id text not null primary key,
  part_movement_id text not null references part_movements (id) on delete cascade,
  unit text not null,
  value text not null,
  pair integer not null check (pair in (0, 1)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (part_movement_id, unit),
  constraint ck_part_movement_quantities_unit check (unit in ('kg', 'cal', 'cal/h', 'm', 'cm', 's', 'min')),
  constraint ck_part_movement_quantities_value check (cast(value as real) > 0
    and cast(value as real) <= case unit when 'kg' then 500 when 'cm' then 200 else 99999.99 end),
  constraint ck_part_movement_quantities_pair check (unit = 'kg' or not pair)
) strict;
CREATE TABLE part_movements (
  id text not null primary key,
  part_id text not null references session_parts (id) on delete cascade,
  position integer not null,
  set_position integer not null,
  movement_id text not null references movements (id) on delete restrict,
  is_warmup integer not null check (is_warmup in (0, 1)),
  is_buy_in integer not null check (is_buy_in in (0, 1)),
  block integer not null,
  interval_seconds integer,
  reps integer,
  pr_declined integer not null check (pr_declined in (0, 1)),
  rest_seconds integer,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')), max_unit text constraint ck_part_movements_max_unit check (
    max_unit is null or (max_unit in ('reps', 'cal', 'm') and rest_seconds is null)),
  unique (part_id, position, set_position),
  constraint ck_part_movements_position check (position between 0 and 14),
  constraint ck_part_movements_set_position check (set_position between 0 and 19),
  constraint ck_part_movements_reps check (reps between 1 and 999),
  constraint ck_part_movements_interval check (interval_seconds between 10 and 600),
  constraint ck_part_movements_block check (block between 0 and 14),
  constraint ck_part_movements_rest check (
    rest_seconds is null or (rest_seconds between 5 and 1800 and reps is null))
) strict;
CREATE TABLE planned_sets (
  id text not null primary key,
  session_id text not null references sessions (id) on delete cascade,
  position integer not null,
  movement_id text not null references movements (id) on delete restrict,
  reps integer,
  load_kg text,
  pair integer not null check (pair in (0, 1)),
  seconds integer,
  held_seconds integer,
  is_warmup integer not null check (is_warmup in (0, 1)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')), reps_in_reserve integer constraint ck_planned_sets_reps_in_reserve check (
    reps_in_reserve is null or reps_in_reserve between 0 and 5),
  unique (session_id, position)
) strict;
CREATE TABLE pr_attempt_dismissals (
  id text not null primary key,
  movement_id text not null references movements (id) on delete restrict,
  reps integer not null,
  estimate_kg text not null,
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (movement_id, reps),
  constraint ck_pr_attempt_dismissals_reps check (reps in (1, 3, 5))
) strict;
CREATE TABLE rep_max_records (
  id text not null primary key,
  movement_id text not null references movements (id) on delete restrict,
  session_id text references sessions (id) on delete cascade,
  reps integer not null,
  load_kg text not null,
  performed_on text check (performed_on is date(performed_on)) not null,
  note text check (length(note) <= 300),
  notified_at text check (notified_at is strftime('%Y-%m-%dT%H:%M:%fZ', notified_at)),
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  updated_at text check (updated_at is strftime('%Y-%m-%dT%H:%M:%fZ', updated_at)) not null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_rep_max_records_reps check (reps between 1 and 20),
  constraint ck_rep_max_records_load check (cast(load_kg as real) > 0 and cast(load_kg as real) <= 500)
) strict;
CREATE TABLE session_drafts (
  id text not null primary key,
  content text not null check (json_valid(content))
) strict;
CREATE TABLE session_feelings (
  id text not null primary key references sessions (id) on delete cascade,
  fatigue integer,
  soreness integer,
  rated_at text not null check (rated_at is strftime('%Y-%m-%dT%H:%M:%fZ', rated_at)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_session_feelings_fatigue check (fatigue between 0 and 10),
  constraint ck_session_feelings_soreness check (soreness between 0 and 6),
  constraint ck_session_feelings_answered check (fatigue is not null or soreness is not null)
) strict;
CREATE TABLE session_parts (
  id text not null primary key,
  session_id text not null references sessions (id) on delete cascade,
  position integer not null,
  type text not null,
  description text,
  source_kind text not null,
  source_text text check (length(source_text) <= 2000),
  times integer not null,
  block_rounds text,
  is_warmup integer not null check (is_warmup in (0, 1)),
  benchmark_key text,
  benchmark_version text,
  rest_seconds integer,
  duration_seconds integer,
  rounds integer,
  extra_reps integer,
  last_round_reps text,
  time_cap_seconds integer,
  outcome text,
  time_seconds integer,
  reps_missing integer,
  reps_at_cap integer,
  interval_seconds integer,
  interval_count integer,
  total_reps integer,
  cap_seconds integer,
  first_pr_search integer check (first_pr_search in (0, 1)),
  note text,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')), set_rest_seconds integer constraint ck_session_parts_set_rest check (
    set_rest_seconds is null or (type = 'strength' and set_rest_seconds between 5 and 1800)),
  unique (session_id, position),
  constraint ck_session_parts_position check (position between 0 and 9),
  constraint ck_session_parts_warmup check (type not in ('free_form', 'rest') or not is_warmup),
  constraint ck_session_parts_times check (times between 1 and 10 and (type not in ('free_form', 'rest') or times = 1)),
  constraint ck_session_parts_type check (type in ('free_form', 'amrap', 'for_time', 'emom', 'strength', 'accessory', 'rest')),
  constraint ck_session_parts_description check ((type not in ('strength', 'rest') or description is null)
    and (type <> 'free_form' or description is not null)
    and (description is null or length(description) between 1 and 2000)),
  constraint ck_session_parts_source check ((source_kind = 'manual' and source_text is null)
    or (source_kind in ('text', 'image') and source_text is not null)),
  constraint ck_session_parts_amrap check ((type = 'amrap') = (duration_seconds is not null)
    and (type = 'amrap' or (rounds is null and extra_reps is null))
    and (type <> 'amrap' or (duration_seconds between 1 and 7200
      and ((rounds is null and extra_reps is null and last_round_reps is null)
        or (rounds is not null and extra_reps is not null and rounds >= 0 and extra_reps >= 0
          and rounds + extra_reps > 0))))),
  constraint ck_session_parts_for_time check ((type = 'for_time' or (outcome is null and time_cap_seconds is null
      and time_seconds is null and reps_at_cap is null and reps_missing is null))
    and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200)
      and ((outcome is null and time_seconds is null and reps_at_cap is null and reps_missing is null)
        or (outcome is not null and outcome = 'finished' and time_seconds is not null
          and time_seconds between 1 and 35999 and reps_at_cap is null and reps_missing is null
          and (time_cap_seconds is null or time_seconds <= time_cap_seconds))
        or (outcome is not null and outcome = 'capped' and time_cap_seconds is not null and time_seconds is null
          and (reps_missing is null) <> (reps_at_cap is null) and (reps_missing is null or reps_missing >= 1)
          and (reps_at_cap is null or reps_at_cap >= 0)))))),
  constraint ck_session_parts_emom check (
    (type = 'emom') = (interval_seconds is not null and interval_count is not null)
    and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120))),
  constraint ck_session_parts_emom_total check (
    total_reps is null or (type = 'emom' and total_reps between 1 and 99999)),
  constraint ck_session_parts_last_round check (
    last_round_reps is null or (type = 'amrap' and json_array_length(last_round_reps) between 1 and 15)),
  constraint ck_session_parts_block_rounds check (
    block_rounds is null or (json_array_length(block_rounds) between 1 and 15 and times = 1)),
  constraint ck_session_parts_rest check ((type = 'rest') = (rest_seconds is not null)
    and (rest_seconds is null or rest_seconds between 5 and 1800)),
  constraint ck_session_parts_benchmark check ((benchmark_key is null) = (benchmark_version is null)
    and (benchmark_key is null or (type in ('amrap', 'for_time', 'emom')
      and benchmark_version in ('rx', 'scaled', 'beginner')))),
  constraint ck_session_parts_strength check ((type = 'strength') = (cap_seconds is not null)
    and (cap_seconds is null or cap_seconds between 1 and 7200) and (type = 'strength' or note is null)
    and (note is null or length(note) <= 300))
) strict;
CREATE TABLE sessions (
  id text not null primary key,
  performed_on text check (performed_on is date(performed_on)) not null,
  performed_at text check (performed_at is strftime('%H:%M:%S', performed_at)) not null,
  notes text check (length(notes) <= 2000),
  rpe integer,
  duration_seconds integer,
  duration_source text,
  is_planned integer not null check (is_planned in (0, 1)),
  planned_skills text not null check (json_valid(planned_skills)),
  area_key text check (length(area_key) <= 40),
  planned_lifts text not null check (json_valid(planned_lifts)),
  reminded_before_at text check (reminded_before_at is strftime('%Y-%m-%dT%H:%M:%fZ', reminded_before_at)),
  reminded_after_at text check (reminded_after_at is strftime('%Y-%m-%dT%H:%M:%fZ', reminded_after_at)),
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  updated_at text check (updated_at is strftime('%Y-%m-%dT%H:%M:%fZ', updated_at)) not null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')), adjustment text constraint ck_sessions_adjustment check (
    adjustment is null or (adjustment in ('lighten', 'recover', 'lightenWod') and is_planned = 0)),
  constraint ck_sessions_rpe check (rpe is null or (rpe between 1 and 10 and not is_planned)),
  constraint ck_sessions_duration check ((duration_seconds is null and duration_source is null)
    or (duration_seconds is not null and duration_source is not null
      and duration_seconds between 1 and 86400 and duration_source in ('run', 'typed') and not is_planned))
) strict;
CREATE TABLE site_copies (
  id text not null primary key,
  copied_at text not null check (copied_at is strftime('%Y-%m-%dT%H:%M:%fZ', copied_at)),
  figures text not null check (json_valid(figures)),
  differences text not null check (json_valid(differences))
) strict;
CREATE TABLE site_switches (
  id text not null primary key check (id = 'site'),
  copy text not null,
  exported_at text not null check (exported_at is strftime('%Y-%m-%dT%H:%M:%fZ', exported_at)),
  copied_at text not null check (copied_at is strftime('%Y-%m-%dT%H:%M:%fZ', copied_at)),
  figures text not null check (json_valid(figures)),
  kept text not null check (kept in ('site', 'phone')),
  left_out text not null check (json_valid(left_out)),
  first integer not null check (first in (0, 1)),
  backup_id text,
  backup_received_at text check (backup_received_at is strftime('%Y-%m-%dT%H:%M:%fZ', backup_received_at)),
  asked_at text check (asked_at is strftime('%Y-%m-%dT%H:%M:%fZ', asked_at)),
  switched_at text check (switched_at is strftime('%Y-%m-%dT%H:%M:%fZ', switched_at)),
  deletion_from text check (deletion_from is date(deletion_from)),
  constraint ck_site_switches_asked check (asked_at is null or backup_id is not null),
  constraint ck_site_switches_switched check (switched_at is null or asked_at is not null)
) strict;
CREATE TABLE skill_achievements (
  id text not null primary key,
  skill_key text not null unique check (length(skill_key) <= 64),
  level integer not null,
  achieved_on text check (achieved_on is date(achieved_on)) not null,
  note text check (length(note) <= 300),
  created_at text check (created_at is strftime('%Y-%m-%dT%H:%M:%fZ', created_at)) not null,
  updated_at text check (updated_at is strftime('%Y-%m-%dT%H:%M:%fZ', updated_at)) not null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  constraint ck_skill_achievements_level check (level >= 1)
) strict;
CREATE TABLE "strength_sets" (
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
) strict;
CREATE TABLE wearable_records (
  id text not null primary key,
  provider text not null,
  kind text not null,
  source_id text not null check (length(source_id) <= 64),
  starts_at text check (starts_at is strftime('%Y-%m-%dT%H:%M:%fZ', starts_at)) not null,
  fetched_at text check (fetched_at is strftime('%Y-%m-%dT%H:%M:%fZ', fetched_at)) not null,
  data text not null check (json_valid(data)),
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (provider, kind, source_id),
  constraint ck_wearable_records_provider check (provider in ('polar', 'garmin')),
  constraint ck_wearable_records_kind check (kind in ('workout', 'night'))
) strict;
CREATE TABLE workouts (
  id text not null primary key,
  provider text not null,
  source_id text not null check (length(source_id) <= 64),
  sport text not null check (length(sport) <= 40),
  starts_at text check (starts_at is strftime('%Y-%m-%dT%H:%M:%fZ', starts_at)) not null,
  ends_at text check (ends_at is strftime('%Y-%m-%dT%H:%M:%fZ', ends_at)) not null,
  duration_seconds integer not null,
  average_heart_rate integer,
  maximum_heart_rate integer,
  distance_meters integer,
  zone_seconds text,
  zone_lower_limits text,
  zone_upper_limits text,
  heart_rate text check (json_valid(heart_rate)),
  heart_rate_source text,
  device text check (length(device) <= 64),
  session_id text unique references sessions (id) on delete set null,
  dismissed_session_id text references sessions (id) on delete set null,
  changed_at text not null default (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  unique (provider, source_id),
  constraint ck_workouts_provider check (provider in ('polar', 'garmin')),
  constraint ck_workouts_times check (duration_seconds >= 0 and ends_at >= starts_at),
  constraint ck_workouts_heart_rate_source check (heart_rate_source in ('chest', 'wrist')),
  constraint ck_workouts_zones check ((zone_seconds is null and zone_lower_limits is null
      and zone_upper_limits is null)
    or (ifnull(json_array_length(zone_seconds), 0) = 5 and ifnull(json_array_length(zone_lower_limits), 0) = 5
      and ifnull(json_array_length(zone_upper_limits), 0) = 5))
) strict;
CREATE UNIQUE INDEX ix_body_weights_typed on body_weights (measured_on) where source is null;
CREATE INDEX ix_part_movements_movement on part_movements (movement_id);
CREATE INDEX ix_planned_sets_movement on planned_sets (movement_id);
CREATE INDEX ix_rep_max_records_lift on rep_max_records (movement_id, reps, performed_on, created_at);
CREATE INDEX ix_rep_max_records_session on rep_max_records (session_id);
CREATE INDEX ix_session_parts_benchmark on session_parts (benchmark_key);
CREATE INDEX ix_sessions_performed on sessions (performed_on desc, performed_at desc, created_at desc);
CREATE INDEX ix_strength_sets_movement on strength_sets (movement_id);
CREATE INDEX ix_workouts_dismissed on workouts (dismissed_session_id);
CREATE INDEX ix_workouts_starts on workouts (starts_at);
insert into athletes values ('00000000-0000-8000-8000-000000000001', '["core","pulling"]', '60', '17.5', '12', 3, 120, 4, 20, 'women', 168, 0, 'wrist', NULL, '2026-01-05T08:00:00.000Z');
insert into body_weights values ('row-0241', '74.2', NULL, NULL, NULL, NULL, '2026-12-10', NULL, '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into body_weights values ('row-0246', '74.18', 'withings', '2026-12-10T06:12:09.000Z', '11.07', '59.9', '2026-12-10', '07:12:09', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into body_weights values ('row-0247', NULL, 'withings', '2026-12-11T06:12:09.000Z', NULL, NULL, '2026-12-11', '07:12:09', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into bookings values ('1', 'Open Gym - Mezzanine', '2026-12-31', '08:30:00', '10:00:00', 1);
insert into bookings values ('108', 'WOD', '2026-12-28', '18:30:00', '19:30:00', 0);
insert into brand_readings values ('polar', '1797100000', '2026-12-10T19:00:00.000Z', '2026-10-20', '2026-11-12');
insert into deletions values ('body_weights', 'row-0251', '2026-01-05T08:00:00.000Z');
insert into movements values ('ef03c61a-5224-c664-e936-e6cc10864752', 'Back squat', 'back squat', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('dfd08d50-7eaa-ca97-40b9-353ec8a7cf61', 'Front squat', 'front squat', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('d1aaf473-fe7c-f8f7-63e9-ff65ce5d4a3a', 'Thruster', 'thruster', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('df5c55ce-f5e1-fafe-54da-795dc0944d9b', 'Deadlift', 'deadlift', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('988265cd-de35-80e8-3618-007036630742', 'Bench press', 'bench press', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('0468063b-d1f6-77d0-173c-fe4d06002e6a', 'Clean', 'clean', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('5d34c869-46d0-fa1e-f377-e4fdd22e50c0', 'Power clean', 'power clean', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('a812d56c-ae19-ee26-1999-2ea2a4970172', 'Snatch', 'snatch', 1, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('5125baac-0021-0bf8-56fc-3ccd14c65be5', 'Run', 'run', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('395a3462-d88b-6bd0-06e9-3a5c7847c946', 'Row erg', 'row erg', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 'Pull-up', 'pull-up', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('1d2924aa-4ac6-de59-ac8f-f8bcf01a35b2', 'Ring row', 'ring row', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('6bce6c86-002d-d051-ab86-23dd9f960377', 'Burpee', 'burpee', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('dafba367-280c-6eb7-5cab-7286a4431404', 'Air squat', 'air squat', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('2359150e-2e3b-d99c-e23f-a0d55b91b239', 'Push-up', 'push-up', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('5d5ea63c-a321-657d-a35d-3fc53793cd55', 'Wall ball', 'wall ball', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('fedf1be2-b75d-9083-d33d-b00adefd2e3c', 'Bicep curl', 'bicep curl', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('026a7025-c57a-e565-91e9-0465c0e93b59', 'Farmer carry', 'farmer carry', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('266c9327-6da9-92c6-c249-425069a67291', 'Box jump', 'box jump', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('5253a19e-d17e-735e-7921-719b6c369faa', 'Single-leg box pull-up', 'single-leg box pull-up', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', 'Plank', 'plank', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('1f402d30-e8e5-ef35-52ab-cd40ed92b159', 'Front rack hold', 'front rack hold', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('00e42637-508c-a1c1-4e4a-e53a2d79cd07', 'Pendlay row', 'pendlay row', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('93f28138-a064-2b69-d567-f8c4f9054f60', 'DB Row', 'db row', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('c539befe-ed0b-d267-4061-57290444a2d7', 'DB Bench press', 'db bench press', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('21d5092e-b80d-7741-57b0-f875c276d0cb', 'Rest', 'rest', 0, NULL, '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('ca76e76a-af10-ed1b-f2df-d72526178e0f', 'Kip swing', 'kip swing', 0, '13c27fd2-d141-1c14-7978-e7781d887a10', '2026-01-05T08:00:00.000Z', '2026-02-04T08:00:00.000Z', NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('9ed58b56-1976-f301-170d-9079b2a21847', 'Zercher carry', 'zercher carry', 0, '13c27fd2-d141-1c14-7978-e7781d887a10', '2026-01-05T08:00:00.000Z', NULL, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into movements values ('row-0250', 'Tirage du mercredi', 'tirage du mercredi', 0, '00000000-0000-8000-8000-000000000001', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into nights values ('row-0240', 'polar', '2026-12-11', '["night-1","night-2"]', '2026-12-10T22:04:00.000Z', '2026-12-11T05:58:00.000Z', 27000, 48.123456789012344, 51.0, '2026-01-05T08:00:00.000Z');
insert into nights values ('row-0249', 'garmin', '2026-12-11', '[]', '2026-12-10T22:04:00.000Z', '2026-12-11T05:58:00.000Z', 27000, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0017', 'row-0016', 'cal', '12.5', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0020', 'row-0019', 'kg', '9', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0022', 'row-0021', 'm', '400', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0027', 'row-0026', 'kg', '22.5', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0029', 'row-0028', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0032', 'row-0031', 'kg', '10', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0036', 'row-0035', 'm', '800', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0038', 'row-0037', 'cm', '60', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0043', 'row-0042', 'cal', '30', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0053', 'row-0052', 'kg', '80', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0055', 'row-0054', 'cm', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0058', 'row-0057', 'kg', '40', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0062', 'row-0061', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0066', 'row-0065', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0074', 'row-0073', 'cal', '12', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0080', 'row-0079', 's', '30', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0084', 'row-0083', 'kg', '43', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0086', 'row-0085', 'kg', '43', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0088', 'row-0087', 'kg', '43', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0096', 'row-0095', 'min', '2', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0109', 'row-0108', 'kg', '22.5', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0111', 'row-0110', 'kg', '22.5', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0113', 'row-0112', 'kg', '25', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0123', 'row-0122', 'kg', '24', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0126', 'row-0125', 'kg', '60', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0128', 'row-0127', 's', '45', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0129', 'row-0127', 'kg', '10', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0135', 'row-0134', 'm', '40', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0149', 'row-0148', 'm', '2000', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0153', 'row-0152', 'kg', '60', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0157', 'row-0156', 'kg', '22.5', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0159', 'row-0158', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0162', 'row-0161', 'kg', '10', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0170', 'row-0169', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0174', 'row-0173', 'kg', '22.5', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0176', 'row-0175', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0179', 'row-0178', 'kg', '10', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0182', 'row-0181', 'kg', '24', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0185', 'row-0184', 'kg', '60', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0187', 'row-0186', 's', '45', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0188', 'row-0186', 'kg', '10', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0224', 'row-0223', 'kg', '27.5', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0226', 'row-0225', 'kg', '25', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0228', 'row-0227', 'kg', '22.5', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0231', 'row-0230', 'kg', '10', 1, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0234', 'row-0233', 'kg', '50', 0, '2026-01-05T08:00:00.000Z');
insert into part_movement_quantities values ('row-0236', 'row-0235', 'kg', '22.5', 1, '2026-01-05T08:00:00.000Z');
insert into part_movements values ('row-0015', 'row-0018', 0, 0, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0016', 'row-0018', 1, 0, '395a3462-d88b-6bd0-06e9-3a5c7847c946', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0019', 'row-0023', 0, 0, '5d5ea63c-a321-657d-a35d-3fc53793cd55', 0, 0, 0, NULL, 20, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0021', 'row-0023', 1, 0, '5125baac-0021-0bf8-56fc-3ccd14c65be5', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0024', 'row-0025', 0, 0, '6bce6c86-002d-d051-ab86-23dd9f960377', 0, 0, 0, NULL, 5, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0026', 'row-0033', 0, 0, 'c539befe-ed0b-d267-4061-57290444a2d7', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0028', 'row-0033', 1, 0, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0030', 'row-0033', 2, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0031', 'row-0033', 3, 0, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 0, 0, 1, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0035', 'row-0040', 0, 0, '5125baac-0021-0bf8-56fc-3ccd14c65be5', 0, 1, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0037', 'row-0040', 1, 0, '266c9327-6da9-92c6-c249-425069a67291', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0039', 'row-0040', 2, 0, '2359150e-2e3b-d99c-e23f-a0d55b91b239', 0, 0, 0, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0042', 'row-0045', 0, 0, '395a3462-d88b-6bd0-06e9-3a5c7847c946', 0, 1, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0044', 'row-0045', 1, 0, '6bce6c86-002d-d051-ab86-23dd9f960377', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0047', 'row-0050', 0, 0, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 5, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0048', 'row-0050', 1, 0, '2359150e-2e3b-d99c-e23f-a0d55b91b239', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0049', 'row-0050', 2, 0, 'dafba367-280c-6eb7-5cab-7286a4431404', 0, 0, 0, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0052', 'row-0059', 0, 0, 'df5c55ce-f5e1-fafe-54da-795dc0944d9b', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0054', 'row-0059', 1, 0, '266c9327-6da9-92c6-c249-425069a67291', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0056', 'row-0059', 2, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 60, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0057', 'row-0059', 3, 0, 'd1aaf473-fe7c-f8f7-63e9-ff65ce5d4a3a', 0, 0, 1, NULL, 8, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0061', 'row-0063', 0, 0, 'a812d56c-ae19-ee26-1999-2ea2a4970172', 0, 0, 0, NULL, 30, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0065', 'row-0067', 0, 0, 'a812d56c-ae19-ee26-1999-2ea2a4970172', 0, 0, 0, NULL, 30, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0071', 'row-0076', 0, 0, '6bce6c86-002d-d051-ab86-23dd9f960377', 0, 0, 0, 30, 8, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0072', 'row-0076', 1, 0, '2359150e-2e3b-d99c-e23f-a0d55b91b239', 0, 0, 0, 30, 10, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0073', 'row-0076', 2, 0, '395a3462-d88b-6bd0-06e9-3a5c7847c946', 0, 0, 0, 120, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0075', 'row-0076', 3, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 60, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0078', 'row-0081', 0, 0, '2359150e-2e3b-d99c-e23f-a0d55b91b239', 0, 0, 0, 60, 12, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0079', 'row-0081', 1, 0, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', 0, 0, 0, 60, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0083', 'row-0092', 0, 0, 'd1aaf473-fe7c-f8f7-63e9-ff65ce5d4a3a', 0, 0, 0, NULL, 21, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0085', 'row-0092', 0, 1, 'd1aaf473-fe7c-f8f7-63e9-ff65ce5d4a3a', 0, 0, 0, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0087', 'row-0092', 0, 2, 'd1aaf473-fe7c-f8f7-63e9-ff65ce5d4a3a', 0, 0, 0, NULL, 9, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0089', 'row-0092', 1, 0, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 21, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0090', 'row-0092', 1, 1, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0091', 'row-0092', 1, 2, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 9, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0094', 'row-0097', 0, 0, '1d2924aa-4ac6-de59-ac8f-f8bcf01a35b2', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0095', 'row-0097', 1, 0, '395a3462-d88b-6bd0-06e9-3a5c7847c946', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0108', 'row-0120', 0, 0, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0110', 'row-0120', 0, 1, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0112', 'row-0120', 0, 2, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0114', 'row-0120', 1, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 60, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0115', 'row-0120', 1, 1, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0116', 'row-0120', 1, 2, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 120, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0117', 'row-0120', 2, 0, '5253a19e-d17e-735e-7921-719b6c369faa', 0, 0, 0, NULL, 8, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0118', 'row-0120', 2, 1, '5253a19e-d17e-735e-7921-719b6c369faa', 0, 0, 0, NULL, 8, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0119', 'row-0120', 2, 2, '5253a19e-d17e-735e-7921-719b6c369faa', 0, 0, 0, NULL, 6, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0122', 'row-0130', 0, 0, '026a7025-c57a-e565-91e9-0465c0e93b59', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0124', 'row-0130', 1, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0125', 'row-0130', 2, 0, '1f402d30-e8e5-ef35-52ab-cd40ed92b159', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0127', 'row-0130', 3, 0, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0134', 'row-0137', 0, 0, '9ed58b56-1976-f301-170d-9079b2a21847', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0136', 'row-0137', 1, 0, 'ca76e76a-af10-ed1b-f2df-d72526178e0f', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0145', 'row-0146', 0, 0, '54fd5a9d-3dcb-fd0f-86c5-fc31963353d9', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0148', 'row-0150', 0, 0, '5125baac-0021-0bf8-56fc-3ccd14c65be5', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0152', 'row-0154', 0, 0, '5d34c869-46d0-fa1e-f377-e4fdd22e50c0', 0, 0, 0, NULL, 3, 0, NULL, '2026-01-05T08:00:00.000Z', 'cal');
insert into part_movements values ('row-0156', 'row-0163', 0, 0, 'c539befe-ed0b-d267-4061-57290444a2d7', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0158', 'row-0163', 1, 0, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0160', 'row-0163', 2, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0161', 'row-0163', 3, 0, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 0, 0, 1, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0169', 'row-0171', 0, 0, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0173', 'row-0180', 0, 0, 'c539befe-ed0b-d267-4061-57290444a2d7', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0175', 'row-0180', 1, 0, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0177', 'row-0180', 2, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0178', 'row-0180', 3, 0, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 0, 0, 1, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0181', 'row-0189', 0, 0, '026a7025-c57a-e565-91e9-0465c0e93b59', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0183', 'row-0189', 1, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0184', 'row-0189', 2, 0, '1f402d30-e8e5-ef35-52ab-cd40ed92b159', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0186', 'row-0189', 3, 0, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', 0, 0, 0, NULL, NULL, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0223', 'row-0229', 0, 2, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 8, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0225', 'row-0229', 0, 1, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0227', 'row-0229', 0, 0, '93f28138-a064-2b69-d567-f8c4f9054f60', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0230', 'row-0237', 3, 0, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 0, 0, 1, NULL, 15, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0232', 'row-0237', 2, 0, '21d5092e-b80d-7741-57b0-f875c276d0cb', 0, 0, 0, NULL, NULL, 0, 90, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0233', 'row-0237', 1, 0, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 0, 0, 0, NULL, 10, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into part_movements values ('row-0235', 'row-0237', 0, 0, 'c539befe-ed0b-d267-4061-57290444a2d7', 0, 0, 0, NULL, 12, 0, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0190', 'row-0172', 0, 'c539befe-ed0b-d267-4061-57290444a2d7', 12, '22.5', 1, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', 0);
insert into planned_sets values ('row-0191', 'row-0172', 1, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 10, '50', 0, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', 5);
insert into planned_sets values ('row-0192', 'row-0172', 2, 'c539befe-ed0b-d267-4061-57290444a2d7', 12, '22.5', 1, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0193', 'row-0172', 3, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 10, '50', 0, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0194', 'row-0172', 4, 'c539befe-ed0b-d267-4061-57290444a2d7', 12, '22.5', 1, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0195', 'row-0172', 5, '00e42637-508c-a1c1-4e4a-e53a2d79cd07', 10, '50', 0, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0196', 'row-0172', 6, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 15, '10', 1, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0197', 'row-0172', 7, 'fedf1be2-b75d-9083-d33d-b00adefd2e3c', 15, '10', 1, NULL, NULL, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0198', 'row-0172', 8, '026a7025-c57a-e565-91e9-0465c0e93b59', NULL, '24', 1, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0199', 'row-0172', 9, '1f402d30-e8e5-ef35-52ab-cd40ed92b159', NULL, '60', 0, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0200', 'row-0172', 10, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', NULL, '10', 0, 45, 45, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0201', 'row-0172', 11, '026a7025-c57a-e565-91e9-0465c0e93b59', NULL, '24', 1, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0202', 'row-0172', 12, '1f402d30-e8e5-ef35-52ab-cd40ed92b159', NULL, '60', 0, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0203', 'row-0172', 13, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', NULL, '10', 0, 45, 45, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0204', 'row-0172', 14, '026a7025-c57a-e565-91e9-0465c0e93b59', NULL, '24', 1, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0205', 'row-0172', 15, '1f402d30-e8e5-ef35-52ab-cd40ed92b159', NULL, '60', 0, 30, 30, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into planned_sets values ('row-0206', 'row-0172', 16, '76f80bc8-9edd-03c5-d72e-9cfc4a4dfd55', NULL, '10', 0, 45, 45, 0, '2026-01-05T08:00:00.000Z', NULL);
insert into pr_attempt_dismissals values ('row-0244', 'a812d56c-ae19-ee26-1999-2ea2a4970172', 5, '62.5', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into rep_max_records values ('row-0238', 'ef03c61a-5224-c664-e936-e6cc10864752', 'row-0001', 3, '102.5', '2026-12-10', 'Sans ceinture 💪', NULL, '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into rep_max_records values ('row-0243', 'ef03c61a-5224-c664-e936-e6cc10864752', NULL, 1, '102.5', '2026-12-10', NULL, '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into session_drafts values ('new', '{"parts":[]}');
insert into session_feelings values ('row-0001', 4, 2, '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into session_feelings values ('row-0034', 0, NULL, '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into session_parts values ('row-0002', 'row-0001', 0, 'free_form', 'Mobilité, 10 minutes', 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0013', 'row-0001', 1, 'strength', NULL, 'manual', NULL, 2, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, 'Tempo', '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0014', 'row-0001', 2, 'rest', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, 180, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0018', 'row-0001', 3, 'amrap', 'Au tableau', 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, 720, 4, 7, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0023', 'row-0001', 4, 'for_time', NULL, 'manual', NULL, 1, '[2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 900, 'finished', 702, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0025', 'row-0001', 5, 'emom', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 60, 10, 50, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0033', 'row-0001', 6, 'accessory', NULL, 'manual', NULL, 1, '[3,2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0040', 'row-0034', 0, 'amrap', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, 600, 3, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0045', 'row-0041', 0, 'amrap', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, 480, 0, 41, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0050', 'row-0046', 0, 'amrap', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, 1200, 5, 9, '[5,4,0]', NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0059', 'row-0051', 0, 'for_time', NULL, 'manual', NULL, 1, '[3,2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 'finished', 1023, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0063', 'row-0060', 0, 'for_time', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 540, 'capped', NULL, 6, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0067', 'row-0064', 0, 'for_time', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 540, 'capped', NULL, NULL, 143, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0069', 'row-0068', 0, 'for_time', '5 km', 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'finished', 2525, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0076', 'row-0070', 0, 'emom', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 60, 12, 96, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0081', 'row-0077', 0, 'emom', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 60, 10, 70, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0092', 'row-0082', 0, 'for_time', NULL, 'manual', NULL, 1, NULL, 0, 'fran', 'rx', NULL, NULL, NULL, NULL, NULL, 720, 'finished', 312, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0097', 'row-0093', 0, 'accessory', NULL, 'manual', NULL, 2, NULL, 1, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0100', 'row-0093', 1, 'strength', NULL, 'manual', NULL, 1, NULL, 1, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, NULL, '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0106', 'row-0101', 0, 'strength', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 1, 'Barre à vide', '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0120', 'row-0107', 0, 'accessory', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0130', 'row-0121', 0, 'accessory', NULL, 'manual', NULL, 3, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0132', 'row-0131', 0, 'accessory', 'Gainage au choix', 'manual', NULL, 3, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0137', 'row-0133', 0, 'accessory', NULL, 'manual', NULL, 2, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0141', 'row-0138', 0, 'strength', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, NULL, '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0143', 'row-0142', 0, 'free_form', 'Footing
30 minutes', 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0146', 'row-0144', 0, 'amrap', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, 720, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0147', 'row-0144', 1, 'rest', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, 120, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0150', 'row-0144', 2, 'for_time', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 900, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0151', 'row-0144', 3, 'rest', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, 90, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0154', 'row-0144', 4, 'emom', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 90, 8, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0163', 'row-0155', 0, 'accessory', NULL, 'manual', NULL, 1, '[3,2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0168', 'row-0164', 0, 'strength', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, NULL, '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0171', 'row-0164', 1, 'accessory', NULL, 'manual', NULL, 4, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0180', 'row-0172', 0, 'accessory', NULL, 'manual', NULL, 1, '[3,2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0189', 'row-0172', 1, 'accessory', NULL, 'manual', NULL, 3, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0211', 'row-0207', 3, 'strength', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, NULL, '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0222', 'row-0207', 2, 'strength', NULL, 'manual', NULL, 2, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1200, 0, 'Tempo', '2026-01-05T08:00:00.000Z', 90);
insert into session_parts values ('row-0229', 'row-0207', 1, 'accessory', NULL, 'manual', NULL, 1, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into session_parts values ('row-0237', 'row-0207', 0, 'accessory', NULL, 'manual', NULL, 1, '[3,2]', 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0001', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0034', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0041', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0046', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0051', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0060', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0064', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0068', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0070', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0077', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0082', '2026-12-05', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-05T18:30:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0093', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0101', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0107', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0121', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0131', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0133', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0138', '2026-12-03', '18:30:00', NULL, 7, 3900, 'typed', 0, '[]', NULL, '[]', NULL, NULL, '2026-12-03T18:30:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0142', '2026-12-04', '18:30:00', NULL, NULL, 1834, 'run', 0, '[]', NULL, '[]', NULL, NULL, '2026-12-04T18:30:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0144', '2026-12-13', '18:30:00', NULL, NULL, NULL, NULL, 1, '[]', NULL, '[]', NULL, NULL, '2026-12-13T18:30:00.000Z', '2026-12-13T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0155', '2026-12-11', '18:30:00', NULL, NULL, NULL, NULL, 1, '["ring-row","push-up"]', 'mvp-mezzanine', '[]', NULL, NULL, '2026-12-11T18:30:00.000Z', '2026-12-11T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0164', '2026-12-12', '18:30:00', NULL, NULL, NULL, NULL, 1, '[]', 'mvp-floor', '["ef03c61a-5224-c664-e936-e6cc10864752"]', NULL, NULL, '2026-12-12T18:30:00.000Z', '2026-12-12T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into sessions values ('row-0172', '2026-12-10', '18:30:00', NULL, NULL, NULL, NULL, 0, '["ring-row"]', 'mvp-floor', '[]', NULL, NULL, '2026-12-10T18:30:00.000Z', '2026-12-10T18:30:00.000Z', '2026-01-05T08:00:00.000Z', 'lighten');
insert into sessions values ('row-0207', '2026-12-01', '18:30:00', NULL, NULL, NULL, NULL, 0, '[]', NULL, '[]', NULL, NULL, '2026-12-01T18:30:00.000Z', '2026-12-01T18:30:00.000Z', '2026-01-05T08:00:00.000Z', NULL);
insert into site_copies values ('site', '2026-01-05T08:00:00.000Z', '{"sessions":2,"records":2,"prs":2,"skills":1,"totalKg":"1234.5","addedMovements":1,"watch":4}', '[{"area":"prs","site":"3","here":"2","unit":null,"missing":["Power clean, 3RM"],"changed":[]}]');
insert into site_switches values ('site', 'made-up-copy', '2026-12-23T17:03:58.000Z', '2026-01-05T08:00:00.000Z', '{"sessions":2,"records":2,"prs":2,"skills":1,"totalKg":"1234.5","addedMovements":1,"watch":4}', 'phone', '[{"table":"sessions","id":"left-out","at":"2026-12-20T10:00:00.000Z"}]', 0, 'made-up-backup', '2026-12-23T17:20:00.000Z', '2026-12-23T17:21:00.000Z', '2026-12-23T17:21:01.000Z', '2027-01-22');
insert into skill_achievements values ('row-0245', 'pull-up', 3, '2026-11-30', 'L’élastique, « fini »
Enfin.', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z', '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0003', 'row-0013', 0, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, NULL, 1, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0004', 'row-0013', 1, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '60', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0005', 'row-0013', 2, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '95', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0006', 'row-0013', 3, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '95', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0007', 'row-0013', 4, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '105', 0, 0, 1, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0008', 'row-0013', 5, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '105', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0009', 'row-0013', 6, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, 80, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0010', 'row-0013', 7, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, 80, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0011', 'row-0013', 8, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0012', 'row-0013', 9, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 1, '82.5', 0, 0, 1, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0098', 'row-0100', 0, '988265cd-de35-80e8-3618-007036630742', 10, NULL, 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0099', 'row-0100', 1, '988265cd-de35-80e8-3618-007036630742', 5, '40', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0102', 'row-0106', 0, 'dfd08d50-7eaa-ca97-40b9-353ec8a7cf61', 10, NULL, 1, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0103', 'row-0106', 1, 'dfd08d50-7eaa-ca97-40b9-353ec8a7cf61', 3, '30', 0, 0, 0, 5, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0104', 'row-0106', 2, 'dfd08d50-7eaa-ca97-40b9-353ec8a7cf61', 3, '40', 0, 0, 0, 3, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0105', 'row-0106', 3, 'dfd08d50-7eaa-ca97-40b9-353ec8a7cf61', 3, '45', 0, 0, 0, 1, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0139', 'row-0141', 0, 'df5c55ce-f5e1-fafe-54da-795dc0944d9b', 5, NULL, 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0140', 'row-0141', 1, 'df5c55ce-f5e1-fafe-54da-795dc0944d9b', 5, '110.5', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0165', 'row-0168', 0, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, NULL, 1, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0166', 'row-0168', 1, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '80', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0167', 'row-0168', 2, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '102.5', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0208', 'row-0211', 2, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 1, '80', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0209', 'row-0211', 1, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '70', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0210', 'row-0211', 0, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 3, NULL, 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0212', 'row-0222', 9, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 1, '82.5', 0, 0, 1, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0213', 'row-0222', 8, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0214', 'row-0222', 7, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, 80, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0215', 'row-0222', 6, '0468063b-d1f6-77d0-173c-fe4d06002e6a', 2, '75', 0, 0, 0, NULL, 80, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0216', 'row-0222', 5, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '105', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0217', 'row-0222', 4, 'ef03c61a-5224-c664-e936-e6cc10864752', 3, '105', 0, 0, 1, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0218', 'row-0222', 3, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '95', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0219', 'row-0222', 2, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '95', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0220', 'row-0222', 1, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, '60', 0, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into strength_sets values ('row-0221', 'row-0222', 0, 'ef03c61a-5224-c664-e936-e6cc10864752', 5, NULL, 1, 0, 0, NULL, NULL, '2026-01-05T08:00:00.000Z');
insert into wearable_records values ('row-0242', 'polar', 'workout', 'exercise-1', '2026-12-10T17:30:00.000Z', '2026-12-10T19:00:00.000Z', '{"sport":"STRENGTH_TRAINING","samples":"90,91,null"}', '2026-01-05T08:00:00.000Z');
insert into workouts values ('row-0239', 'polar', 'exercise-1', 'strength_training', '2026-12-10T17:30:00.000Z', '2026-12-10T18:30:00.000Z', 3540, 131, 178, NULL, '[600,900,1200,600,240]', '[95,114,133,152,171]', '[114,133,152,171,190]', '[90,null,104]', 'chest', NULL, 'row-0001', NULL, '2026-01-05T08:00:00.000Z');
insert into workouts values ('row-0248', 'garmin', 'exercise-1', 'strength_training', '2026-12-12T08:00:00.000Z', '2026-12-12T08:00:00.000Z', 3540, 131, 178, 5012, NULL, NULL, NULL, NULL, NULL, 'Forerunner 265', NULL, 'row-0034', '2026-01-05T08:00:00.000Z');
pragma user_version = 11;
CREATE TRIGGER athletes_changed after update on athletes when new.changed_at = old.changed_at begin
  update athletes set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER athletes_deleted after delete on athletes begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('athletes', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER athletes_inserted after insert on athletes begin
  delete from deletions where table_name = 'athletes' and row_id = new.id;
end;
CREATE TRIGGER body_weights_changed after update on body_weights when new.changed_at = old.changed_at begin
  update body_weights set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER body_weights_deleted after delete on body_weights begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('body_weights', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER body_weights_inserted after insert on body_weights begin
  delete from deletions where table_name = 'body_weights' and row_id = new.id;
end;
CREATE TRIGGER movements_changed after update on movements when new.changed_at = old.changed_at begin
  update movements set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER movements_deleted after delete on movements begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('movements', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER movements_inserted after insert on movements begin
  delete from deletions where table_name = 'movements' and row_id = new.id;
end;
CREATE TRIGGER nights_changed after update on nights when new.changed_at = old.changed_at begin
  update nights set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER nights_deleted after delete on nights begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('nights', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER nights_inserted after insert on nights begin
  delete from deletions where table_name = 'nights' and row_id = new.id;
end;
CREATE TRIGGER part_movement_quantities_changed after update on part_movement_quantities when new.changed_at = old.changed_at begin
  update part_movement_quantities set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER part_movement_quantities_deleted after delete on part_movement_quantities begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('part_movement_quantities', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER part_movement_quantities_inserted after insert on part_movement_quantities begin
  delete from deletions where table_name = 'part_movement_quantities' and row_id = new.id;
end;
CREATE TRIGGER part_movements_changed after update on part_movements when new.changed_at = old.changed_at begin
  update part_movements set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER part_movements_deleted after delete on part_movements begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('part_movements', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER part_movements_inserted after insert on part_movements begin
  delete from deletions where table_name = 'part_movements' and row_id = new.id;
end;
CREATE TRIGGER planned_sets_changed after update on planned_sets when new.changed_at = old.changed_at begin
  update planned_sets set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER planned_sets_deleted after delete on planned_sets begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('planned_sets', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER planned_sets_inserted after insert on planned_sets begin
  delete from deletions where table_name = 'planned_sets' and row_id = new.id;
end;
CREATE TRIGGER pr_attempt_dismissals_changed after update on pr_attempt_dismissals when new.changed_at = old.changed_at begin
  update pr_attempt_dismissals set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER pr_attempt_dismissals_deleted after delete on pr_attempt_dismissals begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('pr_attempt_dismissals', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER pr_attempt_dismissals_inserted after insert on pr_attempt_dismissals begin
  delete from deletions where table_name = 'pr_attempt_dismissals' and row_id = new.id;
end;
CREATE TRIGGER rep_max_records_changed after update on rep_max_records when new.changed_at = old.changed_at begin
  update rep_max_records set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER rep_max_records_deleted after delete on rep_max_records begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('rep_max_records', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER rep_max_records_inserted after insert on rep_max_records begin
  delete from deletions where table_name = 'rep_max_records' and row_id = new.id;
end;
CREATE TRIGGER session_feelings_changed after update on session_feelings when new.changed_at = old.changed_at begin
  update session_feelings set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER session_feelings_deleted after delete on session_feelings begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('session_feelings', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER session_feelings_inserted after insert on session_feelings begin
  delete from deletions where table_name = 'session_feelings' and row_id = new.id;
end;
CREATE TRIGGER session_parts_changed after update on session_parts when new.changed_at = old.changed_at begin
  update session_parts set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER session_parts_deleted after delete on session_parts begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('session_parts', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER session_parts_inserted after insert on session_parts begin
  delete from deletions where table_name = 'session_parts' and row_id = new.id;
end;
CREATE TRIGGER sessions_changed after update on sessions when new.changed_at = old.changed_at begin
  update sessions set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER sessions_deleted after delete on sessions begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('sessions', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER sessions_inserted after insert on sessions begin
  delete from deletions where table_name = 'sessions' and row_id = new.id;
end;
CREATE TRIGGER skill_achievements_changed after update on skill_achievements when new.changed_at = old.changed_at begin
  update skill_achievements set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER skill_achievements_deleted after delete on skill_achievements begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('skill_achievements', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER skill_achievements_inserted after insert on skill_achievements begin
  delete from deletions where table_name = 'skill_achievements' and row_id = new.id;
end;
CREATE TRIGGER strength_sets_changed after update on strength_sets when new.changed_at = old.changed_at begin
  update strength_sets set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER strength_sets_deleted after delete on strength_sets begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('strength_sets', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER strength_sets_inserted after insert on strength_sets begin
  delete from deletions where table_name = 'strength_sets' and row_id = new.id;
end;
CREATE TRIGGER wearable_records_changed after update on wearable_records when new.changed_at = old.changed_at begin
  update wearable_records set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER wearable_records_deleted after delete on wearable_records begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('wearable_records', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER wearable_records_inserted after insert on wearable_records begin
  delete from deletions where table_name = 'wearable_records' and row_id = new.id;
end;
CREATE TRIGGER workouts_changed after update on workouts when new.changed_at = old.changed_at begin
  update workouts set changed_at = strftime('%Y-%m-%dT%H:%M:%fZ', 'now') where id = new.id;
end;
CREATE TRIGGER workouts_deleted after delete on workouts begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('workouts', old.id, strftime('%Y-%m-%dT%H:%M:%fZ', 'now'));
end;
CREATE TRIGGER workouts_inserted after insert on workouts begin
  delete from deletions where table_name = 'workouts' and row_id = new.id;
end;
