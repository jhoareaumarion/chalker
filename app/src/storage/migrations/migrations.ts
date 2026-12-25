import { tables } from "./001-tables";
import { sessionDrafts } from "./002-session-drafts";
import { siteCopies } from "./003-site-copies";
import { brandReadings } from "./004-brand-readings";

/**
 * The statements that make each version of the database, the first one from nothing. The version is the place in this
 * list, from 1. One that is published is never changed again: docs/how-to/write-a-migration-of-the-app.md.
 */
export const migrations: readonly (readonly string[])[] = [tables, sessionDrafts, siteCopies, brandReadings];
