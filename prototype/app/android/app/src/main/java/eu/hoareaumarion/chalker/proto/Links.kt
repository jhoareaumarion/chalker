package eu.hoareaumarion.chalker.proto

import java.io.IOException
import java.net.URLDecoder
import java.net.URLEncoder
import java.security.MessageDigest
import java.security.SecureRandom
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Base64
import java.util.Locale
import org.json.JSONArray
import org.json.JSONException
import org.json.JSONObject

/** The return addresses are those of the makers' own sample projects: both accept a plain localhost for a test application. */
enum class Provider(val key: String, val label: String, val path: String) {
    POLAR("polar", "Polar", "/oauth2_callback"),
    WITHINGS("withings", "Withings", "/get_token");

    val redirect get() = "http://localhost:$PORT$path"

    companion object {
        const val PORT = 5000
        fun of(key: String?) = entries.firstOrNull { it.key == key } ?: throw LinkError("Service inconnu.")
    }
}

/** A message the athlete can read. It never holds an answer of a service: those can carry ids or health values. */
class LinkError(message: String) : Exception(message)

class Req(val method: String, val url: String, val headers: Map<String, String> = emptyMap(), val body: String? = null)
class Res(val code: Int, val text: String)
fun interface Http { fun send(request: Req): Res }

interface Store {
    fun get(name: String): String?
    fun put(name: String, value: String)
    fun remove(name: String)
    fun clear()
}

/**
 * Sign-in to Polar and Withings, and what is read there. Pure logic: the store, the network and the clock are given.
 * Facts answer the questions of #1060 and go in the report. Values are health data: returned to the screen, never kept.
 */
class Links(private val store: Store, private val http: Http, private val now: () -> Long = System::currentTimeMillis) {

    // ---- What is kept ----

    private fun json(name: String) = store.get(name)?.let(::JSONObject)
    private fun client(p: Provider) = json("${p.key}.client") ?: throw LinkError("Enregistre d’abord l’identifiant et le secret ${p.label}.")
    private fun token(p: Provider) = json("${p.key}.token") ?: throw LinkError("Connecte d’abord ${p.label}.")

    fun hasClient(p: Provider) = store.get("${p.key}.client") != null
    fun isConnected(p: Provider) = store.get("${p.key}.token") != null
    fun facts(p: Provider): Map<String, String> = json("${p.key}.facts")?.let { o -> o.keys().asSequence().sorted().associate { it.substring(1) to o.getString(it) } } ?: emptyMap()

    /** The first character of a stored label is its rank, so that the answers keep one order. */
    private fun fact(p: Provider, rank: Char, label: String, text: String) =
        store.put("${p.key}.facts", (json("${p.key}.facts") ?: JSONObject()).put("$rank$label", text).toString())

    @Synchronized fun saveClient(p: Provider, id: String, secret: String) {
        val (i, s) = id.trim() to secret.trim()
        if (i.isEmpty() || s.isEmpty()) throw LinkError("Il manque l’identifiant ou le secret.")
        if ((i + s).any { it.isWhitespace() }) throw LinkError("L’identifiant et le secret n’ont pas d’espace : copie-les à nouveau.")
        forget(p)
        store.put("${p.key}.client", JSONObject().put("id", i).put("secret", s).toString())
    }

    private fun forget(p: Provider) { store.remove("${p.key}.token"); store.remove("${p.key}.facts") }

    @Synchronized fun clear() = store.clear()

    fun siteStillReads(p: Provider, yes: Boolean) =
        fact(p, '9', "Le site actuel lit toujours ${p.label}", if (yes) "oui" else "non")

    // ---- Sign-in ----

    @Synchronized fun begin(p: Provider): String {
        val id = client(p).getString("id")
        val state = Base64.getUrlEncoder().withoutPadding().encodeToString(ByteArray(32).also(SecureRandom()::nextBytes))
        store.put("pending", JSONObject().put("provider", p.key).put("state", state).put("at", now()).toString())
        val (page, scope) = when (p) {
            Provider.POLAR -> "https://flow.polar.com/oauth2/authorization" to "accesslink.read_all"
            Provider.WITHINGS -> "https://account.withings.com/oauth2_user/authorize2" to "user.metrics"
        }
        return page + "?" + form("response_type" to "code", "client_id" to id, "scope" to scope, "redirect_uri" to p.redirect, "state" to state)
    }

    /** The address the browser came back to, received by the app or pasted. The state serves once, and for ten minutes. */
    fun finish(address: String, pasted: Boolean): Provider {
        val (p, code) = accept(address)
        exchange(p, code, if (pasted) "adresse collée à la main" else "reçu tout seul par l’app")
        return p
    }

    @Synchronized private fun accept(address: String): Pair<Provider, String> {
        val pending = json("pending") ?: throw LinkError("Aucune connexion n’est en cours : appuie d’abord sur « Connecter ».")
        val p = Provider.of(pending.getString("provider"))
        val query = query(address)
        val same = MessageDigest.isEqual(pending.getString("state").toByteArray(), query["state"].orEmpty().toByteArray())
        if (!same || !address.trim().substringBefore('?').endsWith(p.path))
            throw LinkError("Ce retour ne vient pas de la connexion commencée ici. Il est refusé, rien n’a changé.")
        store.remove("pending")
        if (now() - pending.getLong("at") > STATE_LIFE) throw LinkError("La connexion a pris plus de dix minutes. Recommence.")
        query["error"]?.let {
            throw LinkError(if (it == "access_denied") "Tu as refusé l’accès sur la page de ${p.label}. Rien n’a changé." else "${p.label} a refusé la connexion${code(it)}.")
        }
        return p to (query["code"]?.takeIf { it.isNotEmpty() } ?: throw LinkError("${p.label} n’a pas donné de code. Recommence."))
    }

    @Synchronized private fun exchange(p: Provider, code: String, way: String) {
        val answer = requestToken(p, "grant_type" to "authorization_code", "code" to code, "redirect_uri" to p.redirect)
        forget(p)
        keep(p, answer)
        fact(p, '1', "Retour dans l’app", way)
        fact(p, '2', "Durée du jeton d’accès", life(answer))
        fact(p, '3', "Jeton de renouvellement", if (answer.optString("refresh_token").isEmpty()) "aucun" else "oui")
        if (p == Provider.POLAR) register(answer.getString("access_token"))
    }

    /** Polar gives nothing before the athlete is registered with this client. 409: they already are. */
    private fun register(access: String) {
        val member = "essai-" + Base64.getUrlEncoder().withoutPadding().encodeToString(ByteArray(12).also(SecureRandom()::nextBytes))
        val res = send(Provider.POLAR, Req("POST", "$POLAR/v3/users",
            mapOf("Authorization" to "Bearer $access", "Content-Type" to "application/json", "Accept" to "application/json"),
            JSONObject().put("member-id", member).toString()))
        fact(Provider.POLAR, '4', "Inscription auprès de Polar", when (res.code) {
            200, 201 -> "faite (${res.code})"
            409 -> "déjà faite avant (409)"
            403 -> "refusée (403) : il manque un accord sur account.polar.com"
            else -> "échec (${res.code})"
        })
    }

    private fun keep(p: Provider, answer: JSONObject) = store.put("${p.key}.token", JSONObject()
        .put("access", answer.getString("access_token")).put("refresh", answer.optString("refresh_token"))
        .put("until", now() + answer.optLong("expires_in") * 1000).toString())

    private fun life(answer: JSONObject): String {
        val seconds = answer.optLong("expires_in", -1)
        if (seconds < 0) return "non donnée"
        val hours = seconds / 3600.0
        return "$seconds s, soit " + if (hours < 48) "${short(hours)} h" else "${short(hours / 24)} jours"
    }

    private fun requestToken(p: Provider, vararg fields: Pair<String, String>): JSONObject {
        val c = client(p); val id = c.getString("id"); val secret = c.getString("secret")
        val type = "Content-Type" to "application/x-www-form-urlencoded"
        val res = when (p) {
            Provider.POLAR -> send(p, Req("POST", "https://polarremote.com/v2/oauth2/token", mapOf(type, "Accept" to "application/json;charset=UTF-8",
                "Authorization" to "Basic " + Base64.getEncoder().encodeToString("$id:$secret".toByteArray())), form(*fields)))
            Provider.WITHINGS -> send(p, Req("POST", "https://wbsapi.withings.net/v2/oauth2", mapOf(type),
                form("action" to "requesttoken", "client_id" to id, "client_secret" to secret, *fields)))
        }
        val o = try { JSONObject(res.text) } catch (_: JSONException) { JSONObject() }
        if (p == Provider.POLAR && res.code != 200)
            throw LinkError("Polar a refusé le code${code(o.optString("error"))}, réponse ${res.code}. Vérifie l’identifiant, le secret et l’adresse de retour.")
        if (p == Provider.WITHINGS && (res.code != 200 || o.optInt("status", -1) != 0))
            throw LinkError("Withings a refusé le code ou le jeton (réponse ${res.code}, statut ${o.optInt("status", -1)}). Vérifie l’identifiant, le secret et l’adresse de retour, puis recommence : son code ne vaut que 30 secondes.")
        val answer = if (p == Provider.WITHINGS) o.optJSONObject("body") ?: JSONObject() else o
        if (answer.optString("access_token").isEmpty()) throw LinkError("${p.label} a répondu sans jeton.")
        return answer
    }

    // ---- Renewal, Withings only: Polar gives no renewal token ----

    @Synchronized fun renew(forced: Boolean = true) {
        val p = Provider.WITHINGS; val before = token(p)
        val answer = requestToken(p, "grant_type" to "refresh_token", "refresh_token" to before.getString("refresh"))
        if (answer.optString("refresh_token").isEmpty()) answer.put("refresh_token", before.getString("refresh"))
        keep(p, answer) // before anything else: the old renewal token soon stops working
        val changed = { a: String, b: String -> if (answer.getString(a) != before.getString(b)) "changé" else "inchangé" }
        fact(p, '4', "Renouvellement", "réussi, ${if (forced) "à la demande" else "tout seul"} : jeton d’accès ${changed("access_token", "access")}, " +
            "jeton de renouvellement ${changed("refresh_token", "refresh")}, durée ${life(answer)}")
    }

    // ---- Reading ----

    @Synchronized fun read(p: Provider): List<String> = if (p == Provider.POLAR) readPolar() else readWithings()

    private fun polar(path: String): String {
        val res = send(Provider.POLAR, Req("GET", POLAR + path, mapOf("Authorization" to "Bearer " + token(Provider.POLAR).getString("access"), "Accept" to "application/json")))
        return when (res.code) {
            200 -> res.text
            204 -> ""
            401 -> throw LinkError("Polar ne reconnaît plus le jeton (401). Connecte Polar à nouveau.")
            403 -> throw LinkError("Polar refuse la lecture (403) : l’inscription a échoué, ou il manque un accord sur account.polar.com.")
            429 -> throw LinkError("Trop de demandes à Polar (429). Attends un quart d’heure.")
            else -> throw LinkError("Polar a répondu ${res.code}. Réessaie plus tard.")
        }
    }

    private fun readPolar(): List<String> = parsing(Provider.POLAR) {
        val p = Provider.POLAR
        val workouts = polar("/v3/exercises?samples=true&zones=true").let { if (it.isBlank()) JSONArray() else JSONArray(it) }.objects()
            .sortedByDescending { it.optString("start_time") }
        fun samples(w: JSONObject, type: String) = w.optJSONArray("samples")?.objects()?.filter { it.optString("sample-type") == type }.orEmpty()
        fun beats(w: JSONObject) = samples(w, "0").sumOf { s -> s.optString("data").split(',').count { (it.trim().toIntOrNull() ?: 0) > 0 } }
        fact(p, '5', "Séances lues", if (workouts.isEmpty()) "0 (normal avant la première séance envoyée après la connexion)" else
            "${workouts.size}, dont ${workouts.count { beats(it) > 0 }} avec la fréquence cardiaque point par point, " +
            "${workouts.count { (it.optJSONArray("heart_rate_zones")?.length() ?: 0) > 0 }} avec les zones, ${workouts.count { samples(it, "11").isNotEmpty() }} avec les intervalles RR ; " +
            span(workouts.mapNotNull { date(it.optString("start_time")) }))
        val nights = polar("/v3/users/nightly-recharge").let { if (it.isBlank()) JSONArray() else JSONObject(it).optJSONArray("recharges") ?: JSONArray() }.objects()
            .sortedByDescending { it.optString("date") }
        fact(p, '6', "Nuits lues", if (nights.isEmpty()) "0" else
            "${nights.size}, dont ${nights.count { it.has("heart_rate_variability_avg") && !it.isNull("heart_rate_variability_avg") }} avec la RMSSD ; " + span(nights.mapNotNull { date(it.optString("date")) }))

        workouts.take(3).map { w ->
            val zones = w.optJSONArray("heart_rate_zones")?.objects().orEmpty().sortedBy { it.optInt("index") }
                .joinToString(", ") { "Z${it.optInt("index")} ${minutes(it.optString("in-zone"))}" }
            "Séance du ${day(date(w.optString("start_time")))} : ${minutes(w.optString("duration"))}, moyenne ${number(w.optJSONObject("heart_rate"), "average")} bpm, " +
                "max ${number(w.optJSONObject("heart_rate"), "maximum")} bpm, ${beats(w)} points" + if (zones.isEmpty()) ", sans zones" else ", $zones"
        } + nights.take(3).map { n -> "Nuit du ${day(date(n.optString("date")))} : RMSSD ${number(n, "heart_rate_variability_avg")} ms, ${number(n, "heart_rate_avg")} bpm" }
    }

    private fun readWithings(): List<String> {
        val p = Provider.WITHINGS
        var renewed = false
        if (token(p).getLong("until") - now() < 60_000) { renew(false); renewed = true }
        fun ask() = send(p, Req("POST", "https://wbsapi.withings.net/measure",
            mapOf("Authorization" to "Bearer " + token(p).getString("access"), "Content-Type" to "application/x-www-form-urlencoded"),
            form("action" to "getmeas", "meastypes" to "1,6,8,76", "category" to "1", "startdate" to "${now() / 1000 - 365 * 86400}", "enddate" to "${now() / 1000}")))
        fun status(res: Res) = if (res.code == 200) JSONObject(res.text).optInt("status", -1) else res.code
        return parsing(p) {
            var res = ask()
            if (status(res) == 401 && !renewed) { renew(false); res = ask() }
            when (val s = status(res)) {
                0 -> {}
                401 -> throw LinkError("Withings ne reconnaît plus le jeton (401). Connecte Withings à nouveau.")
                601 -> throw LinkError("Trop de demandes à Withings (601). Attends une minute.")
                else -> throw LinkError("Withings a refusé la lecture (statut $s). Réessaie plus tard.")
            }
            val body = JSONObject(res.text).getJSONObject("body")
            val rows = body.optJSONArray("measuregrps")?.objects().orEmpty().map { g ->
                g.getLong("date") to g.getJSONArray("measures").objects().associate { it.getInt("type") to it.getDouble("value") * Math.pow(10.0, it.getInt("unit").toDouble()) }
            }.filter { 1 in it.second }.sortedByDescending { it.first }
            val date = { seconds: Long -> Instant.ofEpochSecond(seconds).atZone(ZoneId.systemDefault()).toLocalDate() }
            fact(p, '5', "Pesées lues, sur un an", if (rows.isEmpty()) "0" else
                "${rows.size}${if (body.optInt("more") != 0) " (il en reste)" else ""}, dont ${rows.count { 6 in it.second || 8 in it.second }} avec la masse grasse, ${rows.count { 76 in it.second }} avec la masse musculaire ; " + span(rows.map { date(it.first) }))
            rows.take(5).map { (at, m) ->
                "Pesée du ${day(date(at))} : ${short(m[1]!!)} kg" + (m[6]?.let { ", graisse ${short(it)} %" } ?: "") +
                    (m[8]?.let { ", masse grasse ${short(it)} kg" } ?: "") + (m[76]?.let { ", muscle ${short(it)} kg" } ?: "")
            }
        }
    }

    // ---- Report: facts only ----

    fun report(phone: String): String = "Chalker (essai), #1060\n$phone\n" + Provider.entries.joinToString("") { p ->
        "\n${p.label}\n" + (facts(p).entries.joinToString("\n") { "- ${it.key} : ${it.value}" }.ifEmpty { "- pas encore connecté" }) + "\n"
    }

    // ---- Small helpers ----

    private fun send(p: Provider, request: Req) = try { http.send(request) } catch (_: IOException) {
        throw LinkError("${p.label} ne répond pas. Vérifie le réseau du téléphone et réessaie.")
    }

    private fun <T> parsing(p: Provider, block: () -> T): T = try { block() } catch (e: LinkError) { throw e } catch (_: Exception) {
        throw LinkError("${p.label} a répondu sous une forme que l’app ne sait pas lire.")
    }

    /** How far back, not which days: the report can be made public. */
    private fun span(days: List<LocalDate>): String {
        if (days.isEmpty()) return "sans date"
        val today = Instant.ofEpochMilli(now()).atZone(ZoneId.systemDefault()).toLocalDate()
        val ago = { d: LocalDate -> (today.toEpochDay() - d.toEpochDay()).coerceAtLeast(0) }
        return "de ${ago(days.min())} à ${ago(days.max())} jours en arrière"
    }

    companion object {
        private const val POLAR = "https://www.polaraccesslink.com"
        const val STATE_LIFE = 10 * 60_000L
        private val DAY = DateTimeFormatter.ofPattern("d MMMM yyyy", Locale.FRANCE)

        private fun form(vararg fields: Pair<String, String>) = fields.joinToString("&") { (k, v) -> "$k=" + URLEncoder.encode(v, "UTF-8") }
        private fun query(address: String) = address.trim().substringAfter('?', "").substringBefore('#').split('&').filter { '=' in it }
            .associate { it.substringBefore('=') to try { URLDecoder.decode(it.substringAfter('='), "UTF-8") } catch (_: IllegalArgumentException) { "" } }
        private fun JSONArray.objects() = (0 until length()).map(::getJSONObject)
        private fun date(text: String) = try { LocalDate.parse(text.take(10)) } catch (_: Exception) { null }
        private fun day(date: LocalDate?) = date?.format(DAY) ?: "date inconnue"
        private fun minutes(iso: String) = try { "${Math.round(Duration.parse(iso).toMillis() / 60000.0)} min" } catch (_: Exception) { "durée inconnue" }
        private fun number(o: JSONObject?, name: String) = if (o == null || !o.has(name) || o.isNull(name)) "?" else short(o.getDouble(name))
        private fun short(n: Double) = String.format(Locale.FRANCE, "%.1f", n).removeSuffix(",0")
        /** An error word such as invalid_grant, and nothing else that a service or another app could slip in. */
        private fun code(word: String) = if (Regex("[a-z_]{3,40}").matches(word)) " ($word)" else ""
    }
}
