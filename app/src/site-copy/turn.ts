/** One at a time: work that uses the same database aside waits for the one before, which may still be tidying up. */
export function newTurn() {
  let last: Promise<unknown> = Promise.resolve();
  return <T>(work: () => Promise<T>): Promise<T> => {
    const done = last.then(work);
    last = done.catch(() => {});
    return done;
  };
}

export type Turn = ReturnType<typeof newTurn>;
