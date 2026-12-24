let added: string | null = null;

/** This lift was just added: its page says it, once. */
export function tellAdded(id: string) {
  added = id;
}

export const wasAdded = (id: string) => added === id;

export function forgetAdded() {
  added = null;
}
