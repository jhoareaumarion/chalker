import { store } from "../store";

/** Why the data cannot be opened: the app shows it in place of its screens. */
export const storageProblem = store<"newer" | "migration" | "other" | null>(null);
