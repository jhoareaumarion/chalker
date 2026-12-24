import { store } from "./store";

/**
 * The id of the session being done, null when there is none. The run (src/run/openRun.ts) sets it, from « Lancer » until
 * the session is saved or left, and the opening of the app on a run that was going on (src/logbook.ts); no other code
 * does. Until it is null no update is offered (src/update).
 */
export const sessionInProgress = store<string | null>(null);
