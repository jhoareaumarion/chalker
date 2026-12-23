import type { Page } from "@playwright/test";

/** What Google Play answers, in the numbers of src/update/googlePlay.ts. */
export interface Play {
  status?: number;
  availability?: number;
  priority?: number;
}

/**
 * Stands in for the Android side of Capacitor: the app believes it is on a phone. Google Play has `version`, or nothing
 * at all, as for an app installed from an APK.
 */
export async function android(page: Page, version?: Play) {
  await page.addInitScript((given) => {
    const listeners: Record<string, (data: unknown) => void> = {};
    const phone = {
      version: given,
      answer: -1,
      back: false,
      calls: [] as string[],
      say: (name: string, data: unknown = {}) => listeners[name]?.(data),
    };
    const promise = (name: string) => ({ name, rtype: "promise" });
    const callback = { name: "addListener", rtype: "callback" };
    const answers: Record<string, (options: { enabled?: boolean }) => unknown> = {
      toggleBackButtonHandler: ({ enabled }) => {
        phone.back = enabled === true;
      },
      check: () => {
        if (!phone.version) throw new Error("ERROR_APP_NOT_OWNED");
        return {
          status: 0,
          done: 0,
          total: 0,
          error: 0,
          availability: 2,
          priority: 5,
          flexible: true,
          ...phone.version,
        };
      },
      start: () => ({ answer: phone.answer }),
      restart: () => {},
    };
    Object.assign(window, {
      phone,
      androidBridge: {},
      Capacitor: {
        PluginHeaders: [
          { name: "App", methods: [callback, promise("toggleBackButtonHandler")] },
          { name: "PlayUpdate", methods: [callback, promise("check"), promise("start"), promise("restart")] },
        ],
        nativePromise: async (_: string, method: string, options: object) => {
          phone.calls.push(method);
          return answers[method]?.(options ?? {});
        },
        nativeCallback: async (
          _: string,
          _method: string,
          { eventName }: { eventName: string },
          listener: () => void,
        ) => {
          listeners[eventName] = listener;
          return eventName;
        },
      },
    });
  }, version);

  type Phone = {
    version: Play | undefined;
    answer: number;
    back: boolean;
    calls: string[];
    say: (name: string, data?: unknown) => void;
  };
  const inPage = <Argument, Result>(does: (phone: Phone, argument: Argument) => Result, argument: Argument) =>
    page.evaluate(`(${does})(window.phone, ${JSON.stringify(argument) ?? "undefined"})`) as Promise<Result>;
  return {
    backIsOurs: () => inPage((phone) => phone.back, null),
    back: () => inPage((phone) => phone.say("backButton"), null),
    /** What Google Play says during a download. */
    progress: (data: object) =>
      inPage((phone, more) => phone.say("progress", { done: 0, total: 0, error: 0, ...more }), data),
    /** What the athlete answers in the window of Google Play: -1 accepts, 0 refuses. */
    answers: (answer: number) =>
      inPage((phone, given) => {
        phone.answer = given;
      }, answer),
    calls: () => inPage((phone) => phone.calls, null),
    /** The app goes behind, then comes back to the front. */
    leaveAndReturn: () => page.evaluate(() => document.dispatchEvent(new Event("visibilitychange"))),
  };
}
