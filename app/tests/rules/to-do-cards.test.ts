import { toDoCardMovements } from "../../src/rules/home-to-do";
import type { SessionPart } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { movements } from "../comparison/made-up";

compare("to-do-cards", ({ parts }: { parts: SessionPart[] }) => toDoCardMovements(parts, movements));
