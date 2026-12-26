import type { ReactNode } from "react";
import { Icon, type IconName } from "../../components/Icon";

/** What is told before connecting an app: an item of a <ul className="card facts">. */
export const Fact = ({ icon, title, children }: { icon: IconName; title: string; children: ReactNode }) => (
  <li>
    <Icon name={icon} />
    <span>
      <strong>{title}</strong> {children}
    </span>
  </li>
);
