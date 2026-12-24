import { useEffect, useRef } from "react";

/**
 * To the first refused field of the form, once for each refusal: the page of the site loads again, here a screen reader
 * would hear nothing.
 */
export function useErrorFocus(errors: readonly unknown[]) {
  const form = useRef<HTMLFormElement>(null);
  const told = useRef(errors);
  useEffect(() => {
    if (told.current === errors) return; // the same ones, also when back returns to the page
    told.current = errors;
    form.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
  }, [errors]);
  return form;
}
