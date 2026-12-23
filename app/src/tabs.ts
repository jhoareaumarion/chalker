import type { IconName } from "./components/Icon";
import { common } from "./texts/texts";

/** The five tabs of the site, in its order. The first one is where the app starts. */
export const tabs = [
  { address: "/", icon: "i-home", text: common("Nav.Home") },
  { address: "/sessions", icon: "i-sessions", text: common("Nav.Sessions") },
  { address: "/prs", icon: "i-prs", text: common("Nav.Prs") },
  { address: "/skills", icon: "i-skills", text: common("Nav.Skills") },
  { address: "/profile", icon: "i-profile", text: common("Nav.Profile") },
] as const satisfies readonly { address: string; icon: IconName; text: string }[];

export const isTab = (address: string) => tabs.some((tab) => tab.address === address);
