import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import { followAccount } from "./account/account";
import { followBack } from "./android";
import { followBackups } from "./backup/automatically";
import { followPeppy } from "./bookings/automatically";
import { followConnections } from "./connections/connections";
import { followLogbook } from "./logbook";
import { followLinks } from "./navigation";
import { followReadings } from "./readings/automatically";
import { followReminders } from "./reminders/reminders";
import { followReports } from "./reports/reports";
import { followSwitch } from "./switch/switch";
import { followUpdates } from "./update/update";

const root = document.getElementById("app");
if (!root) throw new Error("index.html has no #app");
createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
void followLogbook();
followLinks();
followBack();
followUpdates();
followAccount();
followConnections();
followBackups();
followReadings();
followPeppy();
followSwitch();
followReminders();
followReports();
