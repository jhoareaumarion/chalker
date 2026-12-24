const uuid = (bytes: Uint8Array, version: number) => {
  const all = bytes.slice(0, 16);
  all[6] = ((all[6] ?? 0) & 0x0f) | (version << 4);
  all[8] = ((all[8] ?? 0) & 0x3f) | 0x80;
  return Array.from(all, (byte) => byte.toString(16).padStart(2, "0"))
    .join("")
    .replace(/^(.{8})(.{4})(.{4})(.{4})/, "$1-$2-$3-$4-");
};

/** The id of a new row, a UUID of version 7 as on the site: what a rule takes as `newId`. */
export function newId(): string {
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  let time = Date.now();
  for (let i = 5; i >= 0; i--) {
    bytes[i] = time % 256;
    time = Math.floor(time / 256);
  }
  return uuid(bytes, 7);
}

/**
 * The id of a movement of the seed, worked out from its key (a UUID of version 8): the same on every phone, so that the
 * sessions of one can be read by another (ADR 0066, section 8).
 */
export async function seededMovementId(nameKey: string): Promise<string> {
  const text = new TextEncoder().encode(`chalker/movements/${nameKey}`);
  return uuid(new Uint8Array(await crypto.subtle.digest("SHA-256", text)), 8);
}
