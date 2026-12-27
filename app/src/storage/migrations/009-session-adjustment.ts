/**
 * What the nights suggested and the athlete accepted before the run (#1366): the loads that a lightening lowered must not
 * set those of the next Renfo. Null for the sessions saved before, which nothing can tell.
 */
export const sessionAdjustment: readonly string[] = [
  `alter table sessions add column adjustment text constraint ck_sessions_adjustment check (
    adjustment is null or (adjustment in ('lighten', 'recover', 'lightenWod') and is_planned = 0))`,
];
