import { registerPlugin } from "@capacitor/core";
import type { BackupFiles } from "../../src/backup/backup";

// In place of node-files.ts on a phone: Backup.java itself.

export const newFiles = () => registerPlugin<BackupFiles>("Backup");
