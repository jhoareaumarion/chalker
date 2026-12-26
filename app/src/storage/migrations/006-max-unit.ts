/**
 * What a movement is asked for as many as possible of: reps, calories or metres (ADR 0071). Nothing is filled in: a max of
 * reps logged before, or copied from the site, is still told from its line alone (`amrapPartMaxUnit`).
 */
export const maxUnit: readonly string[] = [
  `alter table part_movements add column max_unit text constraint ck_part_movements_max_unit check (
    max_unit is null or (max_unit in ('reps', 'cal', 'm') and rest_seconds is null))`,
];
