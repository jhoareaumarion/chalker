/** SQLite says "database or disk is full"; Android adds its own words around it. */
export const isFull = (error: unknown) => /disk is full|SQLITE_FULL|ENOSPC|no space left/i.test(String(error));
