import { Icon } from "../../components/Icon";
import { useConnectedApps } from "./apps";
import { brandWords, texts } from "./words";

/** After a restore, among its facts: the accesses are in no backup (6 of connecter-appli-ecrans.html). */
export function AppsToReconnect() {
  const [first, second] = (useConnectedApps() ?? []).filter(({ status }) => status === "again");
  if (!first) return null;
  const { name } = brandWords[first.brand];
  return (
    <li>
      <Icon name="i-profile" />
      <span>
        <strong>{texts("Restored")}</strong>{" "}
        {second ? texts("Restored.Both", name, brandWords[second.brand].name) : texts("Restored.One", name)}
      </span>
    </li>
  );
}
