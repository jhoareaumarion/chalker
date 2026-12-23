import { cardioDoseOf, cardioDoseZoneMinutes } from "../../src/rules/cardio-dose";
import { compare } from "../comparison/compare";

compare("cardio-doses", ({ zoneSeconds }: { zoneSeconds: number[] | null }) => ({
  minutes: cardioDoseZoneMinutes(zoneSeconds),
  dose: cardioDoseOf(zoneSeconds),
}));
