package eu.hoareaumarion.chalker.proto

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import androidx.core.app.ServiceCompat
import java.net.HttpURLConnection
import java.net.InetAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketTimeoutException
import java.net.URL
import kotlin.concurrent.thread

/** The one [Links] of the app, and the last message for the screen. */
object Hub {
    @Volatile var message = ""
    @Volatile var ok = false
    private var links: Links? = null

    @Synchronized fun links(context: Context) = links ?: Links(Vault(context.applicationContext), ::send).also { links = it }

    fun say(text: String, good: Boolean) { message = text; ok = good }

    /** Redirects are not followed: a secret goes to the address written here and nowhere else. */
    private fun send(request: Req): Res {
        val c = URL(request.url).openConnection() as HttpURLConnection
        try {
            c.requestMethod = request.method; c.instanceFollowRedirects = false; c.connectTimeout = 10_000; c.readTimeout = 30_000; c.useCaches = false
            request.headers.forEach(c::setRequestProperty)
            request.body?.let { c.doOutput = true; c.outputStream.use { o -> o.write(it.toByteArray()) } }
            val code = c.responseCode
            return Res(code, (if (code >= 400) c.errorStream else c.inputStream)?.use { String(it.readBytes()) }.orEmpty())
        } finally { c.disconnect() }
    }
}

/**
 * Listens on this phone only, while the athlete is on the page of Polar or Withings: the browser comes back to localhost.
 * In the foreground, because Android freezes an app left behind the browser, and the code of Withings lives 30 seconds.
 */
class SignInService : Service() {
    @Volatile private var server: ServerSocket? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val type = if (Build.VERSION.SDK_INT >= 34) ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE else 0
        ServiceCompat.startForeground(this, 60, notification(), type)
        if (server == null) try {
            val s = ServerSocket(Provider.PORT, 8, InetAddress.getByName("127.0.0.1")).apply { soTimeout = 1000 }
            server = s
            thread(name = "sign-in") { listen(s) }
        } catch (_: java.io.IOException) {
            Hub.say("L’app ne peut pas attendre le retour du navigateur. Colle l’adresse à la main ci-dessous.", false)
            stopSelf()
        }
        until = System.currentTimeMillis() + Links.STATE_LIFE
        return START_NOT_STICKY
    }

    @Volatile private var until = 0L

    private fun listen(s: ServerSocket) {
        try {
            while (!s.isClosed && System.currentTimeMillis() < until) try {
                s.accept().use { if (answer(it)) return }
            } catch (_: SocketTimeoutException) {} catch (_: java.io.IOException) {}
        } finally { s.close(); stopSelf() }
    }

    /** True once a return was accepted, or refused by the service. A foreign return changes nothing: the app goes on waiting. */
    private fun answer(socket: Socket): Boolean {
        socket.soTimeout = 3000
        val line = StringBuilder(); val input = socket.getInputStream()
        while (line.length < 8192) { val b = input.read(); if (b < 0 || b == '\n'.code) break; line.append(b.toChar()) }
        val (method, target) = line.trim().split(' ').let { it[0] to it.getOrElse(1) { "" } }
        if (method != "GET" || Provider.entries.none { target.substringBefore('?') == it.path }) { page(socket, 404, "Rien ici."); return false }
        return try {
            val p = Hub.links(this).finish(target, pasted = false)
            Hub.say("${p.label} est connecté.", true); page(socket, 200, "${p.label} est connecté."); true
        } catch (e: Exception) {
            val text = (e as? LinkError)?.message ?: "La connexion a échoué."
            Hub.say(text, false); page(socket, 400, text)
            !text.startsWith(FOREIGN)
        }
    }

    private fun page(socket: Socket, code: Int, text: String) {
        val html = """<!DOCTYPE html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Chalker (essai)</title>
<body style="font:1.25rem sans-serif;padding:1.5rem"><p>$text</p><p><a href="chalker-essai://retour">Revenir dans Chalker</a></p><script>history.replaceState(null,"","/")</script></body></html>""".toByteArray()
        socket.getOutputStream().apply {
            write("HTTP/1.1 $code OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: ${html.size}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n".toByteArray())
            write(html); flush()
        }
    }

    private fun notification(): Notification {
        getSystemService(NotificationManager::class.java).createNotificationChannel(NotificationChannel("sign-in", "Connexion à un service", NotificationManager.IMPORTANCE_LOW))
        return Notification.Builder(this, "sign-in").setSmallIcon(applicationInfo.icon).setContentTitle("Connexion en cours")
            .setContentText("Termine sur la page du navigateur.")
            .setContentIntent(PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)).build()
    }

    override fun onDestroy() { server?.close(); server = null }

    private companion object { const val FOREIGN = "Ce retour" }
}
