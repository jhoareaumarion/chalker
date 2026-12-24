import { loadProgressionNext } from "../../src/rules/load-progression";
import type { Prescription } from "../../src/rules/renfo-planner";
import type { Session } from "../../src/rules/session";
import type { StandardKind } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import { movements } from "../comparison/made-up";

interface Input {
  sessions: Session[];
  movementId: string;
  bell: StandardKind | null;
  barbell: boolean;
  proposed: Prescription;
}

compare("load-progressions", ({ sessions, movementId, bell, barbell, proposed }: Input) =>
  loadProgressionNext(sessions, movements, movementId, bell, barbell, proposed),
);
