import { readFileSync } from "node:fs";
import { expect, it, vi } from "vitest";
import { Backups } from "../../src/backup/backup";
import { newRecoveryKey } from "../../src/backup/recovery-key";
import { catalogues } from "../../src/catalogues";
import type { LogbookFile } from "../../src/files/phone";
import { saving } from "../../src/files/saving";
import { chooseFile } from "../../src/files/source";
import { restoring } from "../../src/restore/restoring";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { newFiles } from "../backup/node-files";
import { allSessions, fill } from "../storage/made-up";
import { newSqlite } from "../storage/node";

const key = newRecoveryKey();

/** Stands for LogbookFiles.java: the file of the athlete is a buffer, or none. */
function disk() {
  let file: Buffer | null = null;
  let made = "";
  const phone = {
    chooseDestination: vi.fn(async () => {
      file = Buffer.alloc(0);
      return { chosen: true };
    }),
    write: vi.fn(async ({ text, last }: { text: string; last: boolean }) => {
      file = Buffer.concat([file ?? Buffer.alloc(0), Buffer.from(text)]);
      return last ? { name: "chalker-2026-12-24.json" } : {};
    }),
    writeBackup: vi.fn(async () => {
      file = readFileSync(made);
      return { name: "chalker-2026-12-24.sauvegarde" };
    }),
    discard: vi.fn(async () => {
      file = null;
    }),
  };
  const files = newFiles(key);
  return {
    phone,
    files: {
      ...files,
      make: async (options: Parameters<typeof files.make>[0]) => {
        const backup = await files.make(options);
        made = backup.path;
        return backup;
      },
    },
    file: () => file,
    path: () => made,
  };
}

async function logbook() {
  const sqlite = await newSqlite();
  const data = new Database(await openFile(sqlite));
  await fill(data);
  const device = disk();
  const backups = new Backups(sqlite, device.files, async () => data);
  const copies = saving(device.phone, backups, async () => data);
  const states: string[] = [];
  copies.subscribe(() => states.push(copies.get().at));
  return { sqlite, data, device, backups, copies, states };
}

it("saves a protected file with the key of the phone, and it restores the logbook", async () => {
  const from = await logbook();
  await from.copies.save("protected");
  expect(from.copies.get()).toEqual({ at: "saved", kind: "protected", name: "chalker-2026-12-24.sauvegarde" });
  expect(from.states).toEqual(["saving", "saved"]);
  expect(from.device.phone.chooseDestination).toHaveBeenCalledWith({
    name: expect.stringMatching(/^chalker-\d{4}-\d\d-\d\d\.sauvegarde$/),
    type: "application/octet-stream",
  });

  const sqlite = await newSqlite();
  const data = new Database(await openFile(sqlite));
  const backups = new Backups(sqlite, newFiles(), async () => data);
  const restore = restoring(
    backups,
    sqlite,
    async () => data,
    () => catalogues,
  );
  const steps: string[] = [];
  restore.subscribe(() => {
    const now = restore.get();
    steps.push(now.at === "running" ? now.step.step : now.at);
  });
  const phone = {
    chooseSource: async () => ({ chosen: true }),
    receive: async () => ({ path: from.device.path() }),
    stopReceiving: async () => {},
  } as unknown as LogbookFile;
  const picked = await chooseFile(phone, { remove: async () => {} });
  if (picked === null || typeof picked === "string") throw new Error("Nothing was chosen");
  await restore.start(picked, key);
  expect(restore.get()).toMatchObject({ at: "restored", backups: null });
  // Nothing to download.
  expect(steps).toEqual(["open", "open", "place", "restored"]);
  expect((await data.all(sessions)).length).toBe(allSessions.size);
});

it("saves a readable file of all the pieces", async () => {
  const { copies, device } = await logbook();
  await copies.save("readable");
  expect(copies.get()).toMatchObject({ at: "saved", kind: "readable" });
  expect(JSON.parse(String(device.file())).sessions).toHaveLength(allSessions.size);
});

it("says nothing when the window is left", async () => {
  const { copies, device, states } = await logbook();
  device.phone.chooseDestination.mockResolvedValueOnce({ chosen: false });
  await copies.save("protected");
  expect(copies.get()).toEqual({ at: "none" });
  expect(states).not.toContain("saving");
  expect(device.phone.writeBackup).not.toHaveBeenCalled();
});

it.each([
  ["the window that does not open", "chooseDestination", "readable"],
  ["a full phone", "writeBackup", "protected"],
  ["a file that does not take it all", "write", "readable"],
] as const)("%s: no file is left nor announced, and the logbook is whole", async (_, method, kind) => {
  const { copies, device, data } = await logbook();
  device.phone[method].mockRejectedValueOnce(new Error("ENOSPC"));
  await copies.save(kind);
  expect(copies.get()).toEqual({ at: "failed" });
  expect(device.phone.discard).toHaveBeenCalled();
  expect(device.file()).toBeNull();
  expect((await data.all(sessions)).length).toBe(allSessions.size);
  // The next one is not held back.
  await copies.save(kind);
  expect(copies.get().at).toBe("saved");
});

it("saves one at a time", async () => {
  const { copies, device } = await logbook();
  await Promise.all([copies.save("readable"), copies.save("protected")]);
  expect(device.phone.chooseDestination).toHaveBeenCalledTimes(1);
});

it("tells another file from one that cannot be read", async () => {
  const refusing = (code?: string) =>
    ({ chooseSource: () => Promise.reject(Object.assign(new Error("no"), { code })) }) as unknown as LogbookFile;
  const backup = { remove: async () => {} };
  expect(await chooseFile(refusing("not-a-backup"), backup)).toBe("not-a-backup");
  expect(await chooseFile(refusing(), backup)).toBe("unreadable");
  const left = { chooseSource: async () => ({ chosen: false }) } as unknown as LogbookFile;
  expect(await chooseFile(left, backup)).toBeNull();
});
