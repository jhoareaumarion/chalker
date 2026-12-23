import { store } from "./store";

/**
 * Whether a session is being done. The run (#1081) sets it, from « Lancer » until the session is saved or left; no
 * other code does. Until then no update is offered (src/update).
 */
export const sessionInProgress = store(false);
