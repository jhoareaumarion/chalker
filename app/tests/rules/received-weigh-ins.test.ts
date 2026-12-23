import { type ReceivedValue, receivedWeighInGroup } from "../../src/rules/body-weight";
import { compare } from "../comparison/compare";

compare("received-weigh-ins", ({ values }: { values: ReceivedValue[] }) => receivedWeighInGroup(values));
