import { localTime } from "../../src/rules/local-time";
import { compare } from "../comparison/compare";

compare("local-times", ({ instant, zone }: { instant: string; zone: string }) => localTime(new Date(instant), zone));
