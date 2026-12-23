/** The drawings of a sprite, by symbol id. They are written in the page, so that the stylesheet colours them. */
export function drawingsOf(sprite: string): ReadonlyMap<string, string> {
  const symbols = sprite.matchAll(/<symbol id="([a-z0-9-]+)" viewBox="0 0 48 48">(.*?)<\/symbol>/gs);
  return new Map(Array.from(symbols, ([, id = "", drawing = ""]) => [id, drawing]));
}

/** The id of a symbol from a name: « Clean and jerk » is clean-and-jerk. */
export function slugOf(name: string): string {
  return name
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-|-$/g, "");
}
