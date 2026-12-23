/** What a search compares: without accents, spaces, hyphens or capitals, « Pull-up » is « pullup ». */
export function searchKey(text: string): string {
  return text
    .normalize("NFD")
    .replace(/\p{Mn}/gu, "")
    .replace(/[-\s]/g, "")
    .toLowerCase();
}
