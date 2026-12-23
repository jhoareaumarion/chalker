/** The class attribute of the names that apply: `classes("btn", small && "btn-sm")`. */
export function classes(...names: (string | false | null | undefined)[]): string | undefined {
  return names.filter(Boolean).join(" ") || undefined;
}
