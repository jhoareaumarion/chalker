import type { Page } from "./page";

const files = import.meta.glob<Page>("./screens/**/*.page.tsx", { eager: true, import: "default" });
export const pages = Object.values(files);

/** The page of an address and what stands for its `:names`; null when no file has it. */
export function pageAt(address: string, among: readonly Page[] = pages) {
  const exact = among.find((page) => page.address === address);
  if (exact) return { ...exact, slots: {} };
  const parts = address.split("/");
  for (const page of among) {
    const names = page.address.split("/");
    if (names.length !== parts.length) continue;
    if (!names.every((name, at) => name.startsWith(":") || name === parts[at])) continue;
    const slots = names.flatMap((name, at) => (name.startsWith(":") ? [[name.slice(1), parts[at] ?? ""]] : []));
    return { ...page, slots: Object.fromEntries(slots) as Record<string, string> };
  }
  return null;
}
