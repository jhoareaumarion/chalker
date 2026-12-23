import type { Session } from "./db";

// A backup is JSON sealed with AES-256-GCM. Its key is drawn by HKDF-SHA-256 from the recovery key, 160 random bits,
// and a new salt each time. All of it is the browser's Web Crypto. The header is authenticated, not secret.
const ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // Crockford: no I, L, O or U
const HEADER = "chalker-essai-1";
type File = { format: string; salt: string; iv: string; data: string };

export function newRecoveryKey(): string {
  const text = [...crypto.getRandomValues(new Uint8Array(32))].map(b => ALPHABET[b & 31]).join("");
  return grouped(text);
}

const normal = (key: string) => key.toUpperCase().replace(/O/g, "0").replace(/[IL]/g, "1").replace(/[^0-9A-Z]/g, "");
/** A key as it is shown, whatever way it was typed. */
export const grouped = (key: string) => normal(key).match(/.{1,4}/g)?.join("-") ?? "";
const bytes = (text: string) => new TextEncoder().encode(text);

async function cipherKey(recovery: string, salt: Uint8Array<ArrayBuffer>) {
  const base = await crypto.subtle.importKey("raw", bytes(normal(recovery)), "HKDF", false, ["deriveKey"]);
  return crypto.subtle.deriveKey({ name: "HKDF", hash: "SHA-256", salt, info: bytes(HEADER) }, base,
    { name: "AES-GCM", length: 256 }, false, ["encrypt", "decrypt"]);
}

const toBase64 = (b: Uint8Array) => { let s = ""; for (const x of b) s += String.fromCharCode(x); return btoa(s); };
const fromBase64 = (s: string) => Uint8Array.from(atob(s), c => c.charCodeAt(0));

export async function seal(sessions: Session[], recovery: string): Promise<string> {
  const salt = crypto.getRandomValues(new Uint8Array(16)), iv = crypto.getRandomValues(new Uint8Array(12));
  const data = await crypto.subtle.encrypt({ name: "AES-GCM", iv, additionalData: bytes(HEADER) },
    await cipherKey(recovery, salt), bytes(JSON.stringify({ sessions })));
  return JSON.stringify({ format: HEADER, salt: toBase64(salt), iv: toBase64(iv), data: toBase64(new Uint8Array(data)) } satisfies File);
}

export async function unseal(text: string, recovery: string): Promise<Session[]> {
  let file: File;
  try { file = JSON.parse(text); } catch { throw new Error("Ce fichier n’est pas une sauvegarde de Chalker."); }
  if (file?.format !== HEADER) throw new Error("Ce fichier n’est pas une sauvegarde de Chalker.");
  try {
    const plain = await crypto.subtle.decrypt({ name: "AES-GCM", iv: fromBase64(file.iv), additionalData: bytes(HEADER) },
      await cipherKey(recovery, fromBase64(file.salt)), fromBase64(file.data));
    return JSON.parse(new TextDecoder().decode(plain)).sessions;
  } catch { throw new Error("Clé de récupération fausse, ou fichier abîmé. Rien n’a été changé."); }
}
