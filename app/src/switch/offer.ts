import { addDays, type Day } from "../rules/days";
import { store } from "../store";

// « Tu notes encore sur le site ? » on Accueil (1b of passer-a-l-appli-ecrans.html), put off by « Plus tard ».

const KEY = "switch-offer-put-off";
const DAYS = 14;

const state = store(0);

export const offerPutOff = {
  get: state.get,
  subscribe: state.subscribe,
  /** Also when the clock was set back: no day to come holds it. */
  is(today: Day): boolean {
    const day = localStorage.getItem(KEY);
    return day !== null && day <= today && today < addDays(day, DAYS);
  },
  put(today: Day) {
    localStorage.setItem(KEY, today);
    state.set(state.get() + 1);
  },
  forget: () => localStorage.removeItem(KEY),
};
