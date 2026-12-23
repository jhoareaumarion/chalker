import { useSyncExternalStore } from "react";

/** One value kept outside React, because something else than a screen changes it too: Android, Google Play, a link. */
export function store<Value>(value: Value) {
  const listeners = new Set<() => void>();
  return {
    get: () => value,
    set(next: Value) {
      if (Object.is(value, next)) return;
      value = next;
      for (const listener of [...listeners]) listener();
    },
    subscribe(listener: () => void) {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
  };
}

export type Store<Value> = ReturnType<typeof store<Value>>;

export function useStore<Value>({ get, subscribe }: Pick<Store<Value>, "get" | "subscribe">): Value {
  return useSyncExternalStore(subscribe, get, get);
}
