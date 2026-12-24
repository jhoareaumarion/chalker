import { useLayoutEffect, useRef, useState } from "react";

/**
 * After a line was moved or removed, the focus goes to the menu at its new place, or to the button that adds one when
 * none is left: a keyboard and a screen reader stay where they were.
 */
export function useMenuFocus<List extends HTMLElement>() {
  const list = useRef<List>(null);
  const add = useRef<HTMLButtonElement>(null);
  const [asked, setAsked] = useState<{ readonly at: number } | null>(null);
  useLayoutEffect(() => {
    if (!asked) return;
    const menus = list.current?.querySelectorAll<HTMLElement>("summary");
    (menus?.[asked.at] ?? add.current)?.focus();
  }, [asked]);
  return { list, add, focusMenu: (at: number) => setAsked({ at }) };
}
