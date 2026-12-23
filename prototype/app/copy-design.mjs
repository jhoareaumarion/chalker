// The site's own style, copied at build time: css/, the font and the icons keep their relative places.
import { cpSync } from "node:fs";
const from = "../../src/Chalker.Web/wwwroot", to = "public/chalker";
for (const path of ["css", "assets/fonts", "assets/icons.svg"]) cpSync(`${from}/${path}`, `${to}/${path}`, { recursive: true });
