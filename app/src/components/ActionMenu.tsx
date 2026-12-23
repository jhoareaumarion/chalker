import { useEffect, useRef } from "react";
import { Button } from "./Button";
import type { ButtonLook } from "./buttonLook";
import { Icon, type IconName } from "./Icon";

export interface MenuAction {
  text: string;
  icon: IconName;
  onSelect: () => void;
  /** "danger" for « Retirer ». */
  look?: Extract<ButtonLook, "danger">;
  disabled?: boolean;
}

/**
 * The « … » button of a block and its actions. It closes on a choice, on a tap elsewhere and with Escape. The block
 * that holds it is positioned: the menu is in its corner.
 */
export function ActionMenu({ name, actions }: { name: string; actions: readonly MenuAction[] }) {
  const menu = useRef<HTMLDetailsElement>(null);
  const summary = useRef<HTMLElement>(null);
  const close = () => {
    if (menu.current) menu.current.open = false;
  };
  useEffect(() => {
    const elsewhere = (event: MouseEvent) => {
      if (menu.current && event.target instanceof Node && !menu.current.contains(event.target))
        menu.current.open = false;
    };
    document.addEventListener("click", elsewhere);
    return () => document.removeEventListener("click", elsewhere);
  }, []);
  return (
    <details
      ref={menu}
      className="line-menu"
      onKeyDown={(event) => {
        if (event.key !== "Escape" || !menu.current?.open) return;
        close();
        summary.current?.focus();
      }}
    >
      <summary ref={summary} className="btn btn-icon" aria-label={name}>
        <Icon name="i-more" />
      </summary>
      <div className="line-menu-pop">
        {actions.map(({ text, icon, onSelect, look, disabled }) => (
          <Button
            key={text}
            look={look === "danger" ? "ghost-danger" : "ghost"}
            icon={icon}
            disabled={disabled}
            onClick={() => {
              close();
              onSelect();
            }}
          >
            {text}
          </Button>
        ))}
      </div>
    </details>
  );
}
