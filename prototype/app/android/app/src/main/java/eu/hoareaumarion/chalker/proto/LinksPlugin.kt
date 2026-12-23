package eu.hoareaumarion.chalker.proto

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Intent
import android.net.Uri
import android.os.Build
import androidx.browser.customtabs.CustomTabsClient
import androidx.browser.customtabs.CustomTabsIntent
import androidx.core.content.ContextCompat
import com.getcapacitor.JSArray
import com.getcapacitor.JSObject
import com.getcapacitor.Plugin
import com.getcapacitor.PluginCall
import com.getcapacitor.PluginMethod
import com.getcapacitor.annotation.CapacitorPlugin
import kotlin.concurrent.thread

/** The « Connexions » screen. A secret or a token goes in and is never given back to the page. */
@CapacitorPlugin(name = "Links")
class LinksPlugin : Plugin() {
    private val links get() = Hub.links(context)
    private val phone get() = "Version ${context.packageManager.getPackageInfo(context.packageName, 0).versionName}, ${Build.MANUFACTURER} ${Build.MODEL}, Android ${Build.VERSION.RELEASE}"

    /** Off the main thread: network, and a Keystore that can take its time. */
    private fun run(call: PluginCall, block: () -> JSObject) {
        thread {
            try { call.resolve(block()) } catch (e: LinkError) { call.reject(e.message) } catch (_: Exception) { call.reject("Erreur inattendue dans l’app.") }
        }
    }

    private fun state() = JSObject().put("message", Hub.message).put("ok", Hub.ok).put("report", links.report(phone)).also { o ->
        Provider.entries.forEach { p ->
            o.put(p.key, JSObject().put("client", links.hasClient(p)).put("connected", links.isConnected(p)).put("redirect", p.redirect)
                .put("facts", JSArray(links.facts(p).map { JSObject().put("label", it.key).put("text", it.value) })))
        }
    }

    @PluginMethod fun state(call: PluginCall) = run(call) { state() }

    @PluginMethod fun saveClient(call: PluginCall) = run(call) {
        links.saveClient(Provider.of(call.getString("provider")), call.getString("id").orEmpty(), call.getString("secret").orEmpty()); state()
    }

    @PluginMethod fun connect(call: PluginCall) = run(call) {
        val page = Uri.parse(links.begin(Provider.of(call.getString("provider"))))
        Hub.say("", false)
        ContextCompat.startForegroundService(context, Intent(context, SignInService::class.java))
        // A browser by name: a bare address could open the app of Polar or Withings instead of the page.
        val browser = CustomTabsClient.getPackageName(context, null)
        if (browser != null) CustomTabsIntent.Builder().build().apply { intent.setPackage(browser) }.launchUrl(activity, page)
        else activity.startActivity(Intent(Intent.ACTION_VIEW, page))
        state()
    }

    @PluginMethod fun paste(call: PluginCall) = run(call) {
        val p = links.finish(call.getString("address").orEmpty(), pasted = true)
        context.stopService(Intent(context, SignInService::class.java))
        Hub.say("${p.label} est connecté.", true); state()
    }

    @PluginMethod fun read(call: PluginCall) = run(call) {
        val values = links.read(Provider.of(call.getString("provider"))); state().put("values", JSArray(values))
    }

    @PluginMethod fun renew(call: PluginCall) = run(call) {
        links.renew(); val values = links.read(Provider.WITHINGS); state().put("values", JSArray(values))
    }

    @PluginMethod fun site(call: PluginCall) = run(call) {
        links.siteStillReads(Provider.of(call.getString("provider")), call.getBoolean("yes", false)!!); state()
    }

    @PluginMethod fun copyReport(call: PluginCall) = run(call) {
        context.getSystemService(ClipboardManager::class.java).setPrimaryClip(ClipData.newPlainText("Rapport", links.report(phone))); state()
    }

    @PluginMethod fun clear(call: PluginCall) = run(call) {
        context.stopService(Intent(context, SignInService::class.java)); links.clear(); Hub.say("", false); state()
    }
}
