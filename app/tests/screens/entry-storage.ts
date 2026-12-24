/** The database of the test, in place of the one of the phone. */
export const storage: { data: Promise<unknown> } = { data: Promise.resolve() };

export const database = () => storage.data;
