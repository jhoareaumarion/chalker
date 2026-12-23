import { App } from "@capacitor/app";
import { registerPlugin } from "@capacitor/core";
import { grouped, newRecoveryKey, seal, unseal } from "./backup";
import * as db from "./db";
import { links } from "./links";

type RestState = { total: number; left: number; running: boolean; log: string; phone: string };
const Proto = registerPlugin<{
  startRest(o: { seconds: number }): Promise<RestState>;
  pauseRest(): Promise<RestState>; resumeRest(): Promise<RestState>; stopRest(): Promise<RestState>; restState(): Promise<RestState>;
  saveFile(o: { name: string; text: string }): Promise<{ saved: boolean }>;
}>("Proto");

const main = document.querySelector("main")!;
const $ = <T extends HTMLElement>(selector: string) => main.querySelector<T>(selector)!;
const esc = (s: unknown) => String(s ?? "").replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
const icon = (name: string) => `<svg class="icon" aria-hidden="true"><use href="/chalker/assets/icons.svg#i-${name}"/></svg>`;
const clock = (ms: number) => { const s = Math.ceil(ms / 1000); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`; };
const day = (iso: string) => new Date(iso + "T12:00").toLocaleDateString("fr-FR", { weekday: "long", day: "numeric", month: "long", year: "numeric" });

let polling = 0;
let message = "";

// In the prototype the key lies in the page's storage; the app would keep it in the Android Keystore.
function recoveryKey() {
  let key = localStorage.getItem("recovery");
  if (!key) localStorage.setItem("recovery", key = newRecoveryKey());
  return key;
}

function notice() {
  const text = message; message = "";
  return text ? `<div class="alert alert-success" role="status"><div class="alert-body"><p>${esc(text)}</p></div></div>` : "";
}
const fail = (e: unknown) => {
  $("[data-error]").innerHTML = `<div class="alert alert-error" role="alert"><div class="alert-body"><p>${esc(e instanceof Error ? e.message : e)}</p></div></div>`;
};

async function list() {
  const rows = await db.sessions();
  main.innerHTML = `<div class="stack"><h1>Séances</h1>${notice()}
<p class="hint">Essai : données inventées, gardées sur ce téléphone seulement. ${rows.length} séance${rows.length > 1 ? "s" : ""}.</p>
<ul class="stack-sm" id="rows">${rows.map(s => `<li class="day-sep eyebrow">${esc(day(s.performed_on))}</li>
<li class="card"><p class="row-title"><span class="tag">${esc(s.kind)}</span> ${esc(s.title)}</p>${s.notes ? `<p class="muted">${esc(s.notes)}</p>` : ""}${s.rpe ? `<p class="hint">RPE ${s.rpe}</p>` : ""}</li>`).join("")}</ul>
<button class="btn btn-block" id="fill">Ajouter 200 séances inventées</button>
<div class="actionbar actionbar-above-tabs"><a class="btn btn-primary" href="#/nouvelle">${icon("plus")} Nouvelle séance</a></div></div>`;
  $("#fill").onclick = async () => { await db.fill(200); message = "200 séances ajoutées."; await list(); };
}

function form() {
  main.innerHTML = `<form class="stack-lg" novalidate><h1>Nouvelle séance</h1><div data-error></div>
<div class="field"><label for="on">Date</label><input class="input" type="date" id="on" value="${db.localDay(new Date())}"></div>
<div class="field"><label for="kind">Type</label><select class="select" id="kind">${["Force", "AMRAP", "For Time", "EMOM", "Renfo"].map(k => `<option>${k}</option>`).join("")}</select></div>
<div class="field"><label for="title">Séance</label><input class="input" id="title" autocomplete="off" placeholder="Back squat 5 × 5"></div>
<div class="field"><label for="rpe">RPE, de 1 à 10 <span class="optional">(facultatif)</span></label><input class="input" id="rpe" inputmode="numeric"></div>
<div class="field"><label for="notes">Notes <span class="optional">(facultatif)</span></label><textarea class="textarea" id="notes" rows="3"></textarea></div>
<div class="actionbar"><button class="btn btn-primary">${icon("check")} Enregistrer</button></div></form>`;
  $("form").onsubmit = async e => {
    e.preventDefault();
    const value = (id: string) => $<HTMLInputElement>("#" + id).value.trim();
    const rpe = value("rpe") ? Number(value("rpe")) : null;
    if (!value("on") || !value("title")) return fail("Il manque la date ou la séance.");
    if (rpe !== null && !(Number.isInteger(rpe) && rpe >= 1 && rpe <= 10)) return fail("Le RPE va de 1 à 10.");
    try {
      await db.add({ performed_on: value("on"), kind: value("kind"), title: value("title"), notes: value("notes") || null, rpe });
      message = "Séance enregistrée."; history.back();
    } catch (error) { fail(error); }
  };
}

async function timer() {
  main.innerHTML = `<div class="stack"><h1>Minuteur de repos</h1><div data-error></div>
<p class="rest-clock num" id="clock" role="timer"></p>
<div class="btn-row" id="going"><button class="btn btn-primary" id="toggle"></button><button class="btn" id="stop">Arrêter</button></div>
<div class="btn-row" id="choice">${[[90, "1 min 30"], [180, "3 min"], [600, "10 min"]].map(([s, t]) => `<button class="btn btn-primary" data-seconds="${s}">${t}</button>`).join("")}</div>
<p class="hint">Lance un repos, verrouille le téléphone, puis lis le retard ici. Il doit rester sous 2 000 ms.</p>
<div class="card"><p class="row-title">Mesures</p><p class="hint" id="phone"></p><p class="log" id="log"></p></div></div>`;
  let running = false;
  const show = (s: RestState) => {
    running = s.running;
    $("#clock").textContent = clock(s.left);
    $("#going").hidden = !s.total; $("#choice").hidden = !!s.total;
    $("#toggle").textContent = running ? "Pause" : "Reprendre";
    $("#phone").textContent = s.phone; $("#log").textContent = s.log || "Aucun repos encore.";
  };
  const act = (call: Promise<RestState>) => call.then(show, fail);
  $("#toggle").onclick = () => act(running ? Proto.pauseRest() : Proto.resumeRest());
  $("#stop").onclick = () => act(Proto.stopRest());
  main.querySelectorAll<HTMLElement>("[data-seconds]").forEach(b => b.onclick = () => act(Proto.startRest({ seconds: Number(b.dataset.seconds) })));
  await act(Proto.restState());
  polling = window.setInterval(() => act(Proto.restState()), 250);
}

function backup() {
  main.innerHTML = `<div class="stack-lg"><h1>Sauvegarde</h1>${notice()}<div data-error></div>
<div class="card stack"><p class="row-title">Clé de récupération</p><p class="key" id="key">${recoveryKey()}</p>
<p class="hint">Note-la ailleurs que sur ce téléphone. Sans elle, personne ne peut lire la sauvegarde.</p>
<button class="btn btn-primary btn-block" id="save">Sauvegarder dans un fichier</button></div>
<form class="card stack" novalidate><p class="row-title">Restaurer</p>
<div class="field"><label for="file">Fichier de sauvegarde</label><input type="file" id="file"></div>
<div class="field"><label for="recovery">Clé de récupération</label><input class="input" id="recovery" autocomplete="off" autocapitalize="characters" spellcheck="false"></div>
<p class="hint">Les séances de ce téléphone sont remplacées par celles du fichier.</p>
<button class="btn btn-block">Restaurer</button></form></div>`;
  $("#save").onclick = async () => {
    try {
      const rows = await db.sessions();
      const { saved } = await Proto.saveFile({ name: `chalker-essai-${db.localDay(new Date())}.chalker`, text: await seal(rows, recoveryKey()) });
      if (saved) { message = `${rows.length} séances sauvegardées.`; backup(); }
    } catch (error) { fail(error); }
  };
  $("form").onsubmit = async e => {
    e.preventDefault();
    const file = $<HTMLInputElement>("#file").files?.[0], key = $<HTMLInputElement>("#recovery").value;
    if (!file || !key.trim()) return fail("Il faut le fichier et sa clé.");
    try {
      const rows = await unseal(await file.text(), key);
      await db.replaceAll(rows);
      localStorage.setItem("recovery", grouped(key)); // the next backups open with the same key
      message = `${rows.length} séances restaurées.`; location.hash = "#/";
    } catch (error) { fail(error); }
  };
}

async function connections() { polling = await links(main); }

async function route() {
  clearInterval(polling);
  main.onsubmit = main.onclick = null;
  const hash = location.hash || "#/";
  document.querySelectorAll(".mainnav a").forEach(a => a.getAttribute("href") === hash ? a.setAttribute("aria-current", "page") : a.removeAttribute("aria-current"));
  await ({ "#/nouvelle": form, "#/minuteur": timer, "#/sauvegarde": backup, "#/connexions": connections }[hash] ?? list)();
  scrollTo(0, 0);
}

App.addListener("backButton", () => (location.hash || "#/") === "#/" ? App.minimizeApp() : history.back());
addEventListener("hashchange", route);
db.open().then(route, e => { main.textContent = `La base locale ne s’ouvre pas : ${e?.message ?? e}`; });
