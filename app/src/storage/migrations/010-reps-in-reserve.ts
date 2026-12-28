/**
 * The reps the athlete could still have done, said after the last set of a movement of a proposed Renfo (#1369, ADR 0075):
 * 5 stands for 5 or more. Null without an answer, which is never 0, and for the sessions saved before.
 */
export const repsInReserve: readonly string[] = [
  `alter table planned_sets add column reps_in_reserve integer constraint ck_planned_sets_reps_in_reserve check (
    reps_in_reserve is null or reps_in_reserve between 0 and 5)`,
];
