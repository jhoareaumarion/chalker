import { sessionModifications } from "../../src/rules/benchmark-prescription-rules";
import type { Session } from "../../src/rules/session";
import type { Sex } from "../../src/rules/sex";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movements } from "../comparison/made-up";

compare("session-modifications", ({ session, loads }: { session: Session; loads: Sex | null }) =>
  sessionModifications(benchmarkCatalogue, session, movements, loads),
);
