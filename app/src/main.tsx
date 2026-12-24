import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import { followAccount } from "./account/account";
import { followBack } from "./android";
import { followLinks } from "./navigation";
import { openStorage } from "./storage/storage";
import { followUpdates } from "./update/update";

const root = document.getElementById("app");
if (!root) throw new Error("index.html has no #app");
createRoot(root).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
openStorage();
followLinks();
followBack();
followUpdates();
followAccount();
