import { createCipheriv, createDecipheriv, createHash, hkdfSync, randomBytes } from "node:crypto";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { crc32, deflateSync, inflateSync } from "node:zlib";
import type { BackupFiles } from "../../src/backup/backup";

// In place of Backup.java, whose own tests are in android/app/src/test/: the same format, written again from
// docs/reference/backup-file.md with Node alone. It reads what Backup.java makes (format.test.ts), so that page is enough
// to read a backup elsewhere than on Android. On a phone, phone-files.ts takes the place of this module.

const MAGIC = Buffer.from("Chalker\0", "latin1");
const FORMAT = 1;
const HEADER = 52;
const SEGMENT = 2 ** 20;
const TAG = 16;

const refuse = (code: string) => Object.assign(new Error(code), { code });

const derive = (key: string | Buffer, salt: Buffer, info: string | Buffer, length: number) =>
  Buffer.from(hkdfSync("sha256", key, salt, info, length));

const nonceOf = (prefix: Buffer, segment: number, last: boolean) => {
  const end = Buffer.alloc(5);
  end.writeUInt32BE(segment);
  end[4] = Number(last);
  return Buffer.concat([prefix, end]);
};

export function sealed(database: Buffer, key: string): Buffer {
  const salt = randomBytes(16);
  const keys = derive(key, salt, "chalker-backup-1", 48);
  const header = Buffer.concat([MAGIC, Buffer.alloc(8), salt, keys.subarray(32), Buffer.alloc(4)]);
  header.writeUInt32BE(FORMAT, 8);
  header.writeUInt32BE(database.readUInt32BE(60), 12);
  header.writeUInt32BE(crc32(header.subarray(0, 48)), 48);

  const plain = deflateSync(database);
  const streamSalt = randomBytes(32);
  const prefix = randomBytes(7);
  const segmentKey = derive(keys.subarray(0, 32), streamSalt, header, 32);
  const parts = [header, Buffer.from([40]), streamSalt, prefix];
  let from = 0;
  for (let segment = 0; from < plain.length || segment === 0; segment++) {
    const to = Math.min(plain.length, from + SEGMENT - TAG - (segment === 0 ? 40 : 0));
    const cipher = createCipheriv("aes-256-gcm", segmentKey, nonceOf(prefix, segment, to === plain.length));
    parts.push(cipher.update(plain.subarray(from, to)), cipher.final(), cipher.getAuthTag());
    from = to;
  }
  return Buffer.concat(parts);
}

export function unsealed(file: Buffer, key: string, newest: number): Buffer {
  if (!file.subarray(0, 8).equals(MAGIC)) throw refuse("not-a-backup");
  if (file.length < 12) throw refuse("damaged");
  if (file.readUInt32BE(8) > FORMAT) throw refuse("newer");
  const header = file.subarray(0, HEADER);
  if (header.length < HEADER || header.readUInt32BE(48) !== crc32(header.subarray(0, 48))) throw refuse("damaged");
  if (header.readUInt32BE(12) > newest) throw refuse("newer");
  const keys = derive(key, header.subarray(16, 32), "chalker-backup-1", 48);
  if (!keys.subarray(32).equals(header.subarray(32, 48))) throw refuse("wrong-key");
  try {
    const stream = file.subarray(HEADER);
    const segmentKey = derive(keys.subarray(0, 32), stream.subarray(1, 33), header, 32);
    const parts: Buffer[] = [];
    let from = 40;
    for (let segment = 0; from < stream.length || segment === 0; segment++) {
      const to = Math.min(stream.length, (segment + 1) * SEGMENT);
      const nonce = nonceOf(stream.subarray(33, 40), segment, to === stream.length);
      const decipher = createDecipheriv("aes-256-gcm", segmentKey, nonce, { authTagLength: TAG });
      decipher.setAuthTag(stream.subarray(to - TAG, to));
      parts.push(decipher.update(stream.subarray(from, to - TAG)), decipher.final());
      from = to;
    }
    return inflateSync(Buffer.concat(parts));
  } catch {
    throw refuse("damaged");
  }
}

/** `kept` is the key of this phone. */
export const newFiles = (kept?: string): BackupFiles => {
  const made: string[] = [];
  return {
    async make({ database, ...given }) {
      const key = "key" in given ? given.key : kept;
      if (key === undefined) throw refuse("no-key");
      const file = sealed(readFileSync(database), key);
      const path = join(mkdtempSync(join(tmpdir(), "chalker-")), "chalker.backup");
      writeFileSync(path, file);
      made.push(path);
      return { path, size: file.length, sha256: createHash("sha256").update(file).digest("hex"), format: FORMAT };
    },
    open: async ({ path, newest, into, ...given }) => {
      const key = "key" in given ? given.key : kept;
      if (key === undefined) throw refuse("no-key");
      writeFileSync(into, unsealed(readFileSync(path), key, newest));
    },
    remove: async () => {
      for (const path of made.splice(0)) rmSync(path, { force: true });
    },
  };
};
