import { registerPlugin } from "@capacitor/core";

type Service = { client: boolean; connected: boolean; redirect: string; facts: { label: string; text: string }[] };
type State = { message: string; ok: boolean; report: string; polar: Service; withings: Service; values?: string[] };
type Key = "polar" | "withings";
type Of = { provider: Key };
const Links = registerPlugin<{
  state(): Promise<State>; saveClient(o: Of & { id: string; secret: string }): Promise<State>; connect(o: Of): Promise<State>;
  paste(o: { address: string }): Promise<State>; read(o: Of): Promise<State>; renew(): Promise<State>;
  site(o: Of & { yes: boolean }): Promise<State>; copyReport(): Promise<State>; clear(): Promise<State>;
}>("Links");

const SERVICES: [Key, string][] = [["polar", "Polar"], ["withings", "Withings"]];
const esc = (s: unknown) => String(s ?? "").replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
const alertBox = (kind: string, text: string) => `<div class="alert alert-${kind}" role="${kind === "error" ? "alert" : "status"}"><div class="alert-body"><p>${esc(text)}</p></div></div>`;

/** Health values stay in this page's memory: gone when the screen is left. */
export async function links(main: HTMLElement): Promise<number> {
  const values: Partial<Record<Key, string[]>> = {};
  const $ = <T extends HTMLElement>(s: string) => main.querySelector<T>(s)!;
  let seen = "";

  const block = (key: Key, label: string, s: Service) => `<section class="card stack" aria-labelledby="t-${key}">
<h2 id="t-${key}">${label} ${s.connected ? '<span class="tag tag-start">Connecté</span>' : ""}</h2>
<details ${s.client ? "" : "open"}><summary>${s.client ? "Identifiant et secret enregistrés" : "1. Application de test"}</summary>
<form class="stack" data-client="${key}" novalidate>
<p class="hint">Adresse de retour à mettre chez ${label} :</p><p class="key">${esc(s.redirect)}</p>
<div class="field"><label for="id-${key}">Identifiant (client id)</label><input class="input" id="id-${key}" autocomplete="off" autocapitalize="off" spellcheck="false"></div>
<div class="field"><label for="secret-${key}">Secret (client secret)</label><input class="input" type="password" id="secret-${key}" autocomplete="off"></div>
<button class="btn btn-block">${s.client ? "Remplacer" : "Enregistrer"}</button></form></details>
${s.client ? `<button class="btn btn-block ${s.connected ? "" : "btn-primary"}" data-do="connect" data-key="${key}">${s.connected ? "Connecter à nouveau" : `Connecter ${label}`}</button>` : ""}
${s.connected ? `<button class="btn btn-block btn-primary" data-do="read" data-key="${key}">Lire mes données</button>` : ""}
${s.connected && key === "withings" ? `<button class="btn btn-block" data-do="renew" data-key="${key}">Renouveler le jeton maintenant</button>` : ""}
${s.facts.length ? `<h3>Réponses</h3><dl>${s.facts.map(f => `<dt class="hint">${esc(f.label)}</dt><dd>${esc(f.text)}</dd>`).join("")}</dl>` : ""}
${values[key] ? `<h3>Tes données, sur cet écran seulement</h3>${values[key].length ? `<ul class="stack-sm">${values[key].map(v => `<li>${esc(v)}</li>`).join("")}</ul>` : '<p class="hint">Rien à lire pour l’instant.</p>'}` : ""}
${s.connected ? `<p>Demain, après une synchronisation : le site actuel lit-il toujours ${label} ?</p>
<div class="btn-row"><button class="btn" data-do="yes" data-key="${key}">Oui</button><button class="btn" data-do="no" data-key="${key}">Non</button></div>` : ""}
</section>`;

  const mark = (state: State) => JSON.stringify([state.message, state.polar, state.withings]);
  const show = (state: State, error = "", done = "") => {
    seen = mark(state);
    main.innerHTML = `<div class="stack-lg"><h1>Connexions</h1>
<div class="alert alert-warn"><div class="alert-body"><p>Pour cet essai seulement : tu tapes ici le secret d’une application de test. Il est gardé dans le stockage protégé du téléphone. Dans la vraie app, tu ne tapes aucun secret : un petit relais l’ajoute.</p></div></div>
<div data-error>${error ? alertBox("error", error) : done ? alertBox("success", done) : state.message ? alertBox(state.ok ? "success" : "error", state.message) : ""}</div>
${SERVICES.map(([key, label]) => block(key, label, state[key])).join("")}
<form class="card stack" data-paste novalidate><h2>Si le navigateur affiche une erreur</h2>
<p class="hint">Après avoir accepté, si la page « localhost » ne s’ouvre pas : copie son adresse entière et colle-la ici, en moins de 30 secondes pour Withings.</p>
<div class="field"><label for="address">Adresse de la page</label><input class="input" id="address" autocomplete="off" autocapitalize="off" spellcheck="false"></div>
<button class="btn btn-block">Finir la connexion</button></form>
<section class="card stack"><h2>Rapport</h2><p class="hint">Sans donnée de santé, jeton, identifiant ni secret.</p><p class="log">${esc(state.report)}</p>
<button class="btn btn-primary btn-block" data-do="copy">Copier le rapport</button></section>
<section class="card stack"><p class="hint">Efface les identifiants, les secrets, les jetons et les réponses de ce téléphone. Les séances restent. Supprime aussi les applications de test chez Polar et Withings.</p>
<button class="btn btn-danger btn-block" data-do="clear">Tout effacer</button></section></div>`;
  };

  const act = async (call: () => Promise<State>, key?: Key, done = "") => {
    main.querySelectorAll("button").forEach(b => b.disabled = true);
    try {
      const state = await call();
      if (key && state.values) values[key] = state.values;
      last = state; show(state, "", done);
    } catch (e) { show(await Links.state().catch(() => last), e instanceof Error ? e.message : String(e)); }
    if (done || $("[data-error]").childElementCount) scrollTo(0, 0);
  };

  main.onsubmit = e => {
    const form = e.target as HTMLFormElement;
    const provider = form.dataset.client as Key | undefined;
    if (!provider && form.dataset.paste === undefined) return;
    e.preventDefault();
    if (provider) {
      const id = $<HTMLInputElement>(`#id-${provider}`).value, secret = $<HTMLInputElement>(`#secret-${provider}`).value;
      delete values[provider];
      void act(() => Links.saveClient({ provider, id, secret }), undefined, "Identifiant et secret enregistrés.");
    } else { const address = $<HTMLInputElement>("#address").value; void act(() => Links.paste({ address })); }
  };
  main.onclick = e => {
    const button = (e.target as HTMLElement).closest<HTMLElement>("[data-do]"), provider = button?.dataset.key as Key;
    switch (button?.dataset.do) {
      case "connect": return void act(() => Links.connect({ provider }));
      case "read": return void act(() => Links.read({ provider }), provider, "Lecture finie.");
      case "renew": return void act(() => Links.renew(), provider, "Jeton renouvelé, puis relecture avec le nouveau.");
      case "yes": case "no": return void act(() => Links.site({ provider, yes: button.dataset.do === "yes" }));
      case "copy": return void act(() => Links.copyReport(), undefined, "Rapport copié.");
      case "clear":
        if (!confirm("Effacer les secrets et les jetons de ce téléphone ?")) return;
        delete values.polar; delete values.withings;
        return void act(() => Links.clear(), undefined, "Tout est effacé.");
    }
  };

  const nothing: Service = { client: false, connected: false, redirect: "", facts: [] };
  let last: State = { message: "", ok: false, report: "", polar: nothing, withings: nothing };
  try { last = await Links.state(); show(last); } catch (e) { show(last, e instanceof Error ? e.message : String(e)); }
  // The sign-in ends in the background: look for it when the athlete is back.
  return window.setInterval(async () => {
    if (document.hidden) return;
    const state = await Links.state().catch(() => null);
    // A refresh must not wipe what is being typed.
    if (!state || mark(state) === seen || document.activeElement instanceof HTMLInputElement) return;
    last = state; show(state);
  }, 1000);
}
