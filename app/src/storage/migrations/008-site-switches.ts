/**
 * The passage from the site to the app (#1139): one row at most, from the copy that was checked until long after the
 * switch. It is of the logbook that the copy went to, and changes with it: src/switch/.
 */
export const siteSwitches: readonly string[] = [
  `create table site_switches (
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
) strict`,
];
