import type { Day } from "../rules/days";
import { runIsRunnable } from "../rules/run-model";
import type { Session } from "../rules/session";
import { sessionRunIsWod } from "../rules/session-run";

/**
 * Whether « Lancer » is offered for a session: a plan whose day has come. Until #1120, not for one with an AMRAP, an EMOM
 * or a For Time, whose step and score have no screen yet: such a run could not be finished.
 */
export const isRunOffered = (session: Session, today: Day): boolean =>
  runIsRunnable(session, today) && !session.parts.some(sessionRunIsWod);
