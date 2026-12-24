import remindersFr from "../texts/reminders.fr.json";
import { reader } from "../texts/texts";

/**
 * The words of the reminders and of their settings, by the keys of the site (Sessions.fr.resx, Profile.fr.resx). Three
 * differ: they speak of the settings of Android where the site speaks of the browser.
 */
export const texts = reader(remindersFr);
