package eu.hoareaumarion.chalker.proto

import java.io.IOException
import java.time.Instant
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

/** Every answer below is made up. */
class LinksTest {
    private class Memory : Store {
        val all = mutableMapOf<String, String>()
        override fun get(name: String) = all[name]
        override fun put(name: String, value: String) { all[name] = value }
        override fun remove(name: String) { all.remove(name) }
        override fun clear() = all.clear()
    }

    private var clock = Instant.parse("2026-12-23T12:00:00Z").toEpochMilli()
    private val store = Memory()
    private val sent = mutableListOf<Req>()
    private var reply: (Req) -> Res = { throw IOException() }
    private val links = Links(store, { sent += it; reply(it) }, { clock })

    private val polarToken = """{"access_token":"PTOKEN","token_type":"bearer","expires_in":31535999,"x_user_id":10579}"""
    private fun withingsToken(n: Int) = """{"status":0,"body":{"userid":"363","access_token":"WTOKEN$n","refresh_token":"WREFRESH$n","scope":"user.metrics","expires_in":10800}}"""
    private val exercises = """[{"id":"2AC312F","start_time":"2026-12-20T18:40:02","start_time_utc_offset":60,"duration":"PT1H4M","heart_rate":{"average":129,"maximum":171},
        "heart_rate_zones":[{"index":2,"lower-limit":110,"upper-limit":130,"in-zone":"PT12M"},{"index":1,"lower-limit":100,"upper-limit":110,"in-zone":"PT240S"}],
        "samples":[{"recording-rate":5,"sample-type":"0","data":"0,100,102,97"},{"recording-rate":5,"sample-type":"1","data":"1,2"}]},
        {"id":"X","start_time":"2026-12-22T07:00:00","duration":"PT30M"}]"""
    private val nights = """{"recharges":[{"date":"2026-12-22","heart_rate_avg":58,"heart_rate_variability_avg":47},{"date":"2026-12-21","heart_rate_avg":55,"heart_rate_variability_avg":null}]}"""
    private val weighIns = """{"status":0,"body":{"more":0,"measuregrps":[
        {"date":1797750000,"measures":[{"value":72456,"type":1,"unit":-3},{"value":183,"type":6,"unit":-1},{"value":13260,"type":8,"unit":-3},{"value":5612,"type":76,"unit":-2}]},
        {"date":1797060000,"measures":[{"value":731,"type":1,"unit":-1}]}]}}"""

    private fun start(p: Provider) = Regex("state=([^&]+)").find(links.apply { saveClient(p, " cid ", "s3cret") }.begin(p))!!.groupValues[1]
    private fun back(p: Provider, state: String, rest: String = "code=abc") = "${p.path}?$rest&state=$state"
    private fun refused(block: () -> Unit) = assertThrows(LinkError::class.java) { block() }.message!!

    private fun connectPolar(registration: Int = 200) {
        val state = start(Provider.POLAR)
        reply = { when { "token" in it.url -> Res(200, polarToken); it.url.endsWith("/v3/users") -> Res(registration, "{}")
            "exercises" in it.url -> Res(200, exercises); else -> Res(200, nights) } }
        links.finish(back(Provider.POLAR, state), false)
    }
    private fun connectWithings() {
        val state = start(Provider.WITHINGS); reply = { Res(200, withingsToken(1)) }
        links.finish("http://localhost:5000" + back(Provider.WITHINGS, state), true)
    }

    @Test fun `the page asked for holds the return address and never the secret`() {
        links.saveClient(Provider.WITHINGS, "cid", "s3cret")
        val url = links.begin(Provider.WITHINGS)
        assertTrue(url.startsWith("https://account.withings.com/oauth2_user/authorize2?response_type=code&client_id=cid&scope=user.metrics&redirect_uri=http%3A%2F%2Flocalhost%3A5000%2Fget_token&state="))
        assertFalse("s3cret" in url)
        assertTrue(links.begin(Provider.WITHINGS) != url)
    }

    @Test fun `polar - exchange, registration and life of the token`() {
        connectPolar()
        assertEquals("grant_type=authorization_code&code=abc&redirect_uri=http%3A%2F%2Flocalhost%3A5000%2Foauth2_callback", sent[0].body)
        assertEquals("Basic Y2lkOnMzY3JldA==", sent[0].headers["Authorization"])
        assertEquals("Bearer PTOKEN", sent[1].headers["Authorization"])
        assertTrue(sent[1].body!!.contains("\"member-id\":\"essai-"))
        assertEquals("31535999 s, soit 365 jours", links.facts(Provider.POLAR)["Durée du jeton d’accès"])
        assertEquals("faite (200)", links.facts(Provider.POLAR)["Inscription auprès de Polar"])
    }

    @Test fun `polar - already registered is not an error`() {
        connectPolar(409)
        assertTrue(links.isConnected(Provider.POLAR))
        assertEquals("déjà faite avant (409)", links.facts(Provider.POLAR)["Inscription auprès de Polar"])
    }

    @Test fun `polar - workouts and nights`() {
        connectPolar()
        val values = links.read(Provider.POLAR)
        assertEquals("Séance du 22 décembre 2026 : 30 min, moyenne ? bpm, max ? bpm, 0 points, sans zones", values[0])
        assertEquals("Séance du 20 décembre 2026 : 64 min, moyenne 129 bpm, max 171 bpm, 3 points, Z1 4 min, Z2 12 min", values[1])
        assertEquals("Nuit du 22 décembre 2026 : RMSSD 47 ms, 58 bpm", values[2])
        val facts = links.facts(Provider.POLAR)
        assertEquals("2, dont 1 avec la fréquence cardiaque point par point, 1 avec les zones, 0 avec les intervalles RR ; de 3 à 1 jours en arrière", facts["Séances lues"])
        assertEquals("2, dont 1 avec la RMSSD ; de 2 à 1 jours en arrière", facts["Nuits lues"])
    }

    @Test fun `polar - nothing yet`() {
        connectPolar(); reply = { Res(204, "") }
        assertEquals(emptyList<String>(), links.read(Provider.POLAR))
        assertTrue(links.facts(Provider.POLAR)["Séances lues"]!!.startsWith("0 (normal"))
    }

    @Test fun `withings - exchange, weigh-ins`() {
        connectWithings()
        assertEquals("action=requesttoken&client_id=cid&client_secret=s3cret&grant_type=authorization_code&code=abc&redirect_uri=http%3A%2F%2Flocalhost%3A5000%2Fget_token", sent[0].body)
        assertEquals("10800 s, soit 3 h", links.facts(Provider.WITHINGS)["Durée du jeton d’accès"])
        reply = { Res(200, weighIns) }
        val values = links.read(Provider.WITHINGS)
        assertTrue(values[0], values[0].endsWith(" : 72,5 kg, graisse 18,3 %, masse grasse 13,3 kg, muscle 56,1 kg"))
        assertTrue(values[1], values[1].endsWith(" : 73,1 kg"))
        assertTrue(links.facts(Provider.WITHINGS)["Pesées lues, sur un an"]!!.startsWith("2, dont 1 avec la masse grasse, 1 avec la masse musculaire"))
    }

    @Test fun `withings - forced renewal keeps the new renewal token`() {
        connectWithings(); reply = { Res(200, withingsToken(2)) }
        links.renew()
        assertTrue(sent.last().body!!.endsWith("grant_type=refresh_token&refresh_token=WREFRESH1"))
        assertTrue("WREFRESH2" in store.all["withings.token"]!!)
        assertTrue(links.facts(Provider.WITHINGS)["Renouvellement"]!!.startsWith("réussi, à la demande : jeton d’accès changé, jeton de renouvellement changé"))
    }

    @Test fun `withings - a refused renewal keeps the token there is`() {
        connectWithings(); reply = { Res(200, """{"status":601,"body":{}}""") }
        refused { links.renew() }
        assertTrue("WREFRESH1" in store.all["withings.token"]!!)
    }

    @Test fun `withings - a token at its end, or refused, is renewed once before reading`() {
        connectWithings(); sent.clear(); clock += 3 * 3600_000L
        reply = { if ("oauth2" in it.url) Res(200, withingsToken(2)) else Res(200, weighIns) }
        assertEquals(2, links.read(Provider.WITHINGS).size)
        assertEquals("Bearer WTOKEN2", sent.last().headers["Authorization"])

        sent.clear(); reply = { if ("oauth2" in it.url) Res(200, withingsToken(3)) else Res(200, """{"status":401,"body":{}}""") }
        assertTrue("401" in refused { links.read(Provider.WITHINGS) })
        assertEquals(3, sent.size)
    }

    @Test fun `a foreign state is refused and the sign-in goes on`() {
        val state = start(Provider.POLAR)
        assertTrue("refusé" in refused { links.finish(back(Provider.POLAR, "other"), false) })
        refused { links.finish("${Provider.POLAR.path}?code=abc", false) }
        refused { links.finish(back(Provider.WITHINGS, state), false) }
        assertEquals(0, sent.size)
        reply = { Res(200, polarToken) }
        links.finish(back(Provider.POLAR, state), false)
        assertTrue(links.isConnected(Provider.POLAR))
    }

    @Test fun `a state serves once`() {
        connectPolar(); sent.clear()
        assertTrue("Aucune connexion" in refused { links.finish(back(Provider.POLAR, "x"), false) })
        assertEquals(0, sent.size)
    }

    @Test fun `a state too old is refused`() {
        val state = start(Provider.POLAR); clock += Links.STATE_LIFE + 1
        assertTrue("dix minutes" in refused { links.finish(back(Provider.POLAR, state), false) })
        assertEquals(0, sent.size)
    }

    @Test fun `access refused by the athlete`() {
        val state = start(Provider.WITHINGS)
        assertTrue("Tu as refusé" in refused { links.finish(back(Provider.WITHINGS, state, "error=access_denied"), false) })
        assertFalse(links.isConnected(Provider.WITHINGS))
    }

    @Test fun `a refused code says why, without what the service wrote`() {
        val state = start(Provider.POLAR); reply = { Res(400, """{"error":"invalid_grant","error_description":"private 10579"}""") }
        val text = refused { links.finish(back(Provider.POLAR, state), false) }
        assertTrue("invalid_grant" in text); assertFalse("10579" in text)
    }

    @Test fun `no network, and an answer that is not the expected one`() {
        connectPolar(); reply = { throw IOException("host private") }
        assertEquals("Polar ne répond pas. Vérifie le réseau du téléphone et réessaie.", refused { links.read(Provider.POLAR) })
        reply = { Res(200, "<html>") }
        assertTrue("ne sait pas lire" in refused { links.read(Provider.POLAR) })
    }

    @Test fun `the report has no secret, token, id, health value or day`() {
        connectPolar(); links.read(Provider.POLAR); connectWithings(); reply = { Res(200, weighIns) }; links.read(Provider.WITHINGS)
        links.siteStillReads(Provider.POLAR, true)
        val report = links.report("Version 0.4-essai")
        assertTrue("Le site actuel lit toujours Polar : oui" in report)
        for (secret in listOf("cid", "s3cret", "TOKEN", "REFRESH", "10579", "363", "2AC312F", "129", "171", " 47", "58", "72", "18,3", "56", "décembre", "2026"))
            assertFalse(secret, secret in report)
    }

    @Test fun `a new client forgets the old token, and clearing leaves nothing`() {
        connectPolar(); links.saveClient(Provider.POLAR, "other", "other")
        assertFalse(links.isConnected(Provider.POLAR))
        links.clear()
        assertTrue(store.all.isEmpty())
    }
}
