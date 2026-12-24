import type { Day } from "../rules/days";
import { runIsRunnable } from "../rules/run-model";
import type { Session } from "../rules/session";

/** Whether « Lancer » is offered for a session: a plan whose day has come. */
export const isRunOffered = (session: Session, today: Day): boolean => runIsRunnable(session, today);
