package proto

import android.app.Activity
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.provider.Settings
import android.view.View
import android.widget.Button
import android.widget.CheckBox
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import androidx.browser.trusted.TrustedWebActivityIntentBuilder
import com.google.androidbrowserhelper.trusted.TwaLauncher
import net.openid.appauth.AppAuthConfiguration
import net.openid.appauth.AuthorizationException
import net.openid.appauth.AuthorizationRequest
import net.openid.appauth.AuthorizationResponse
import net.openid.appauth.AuthorizationService
import net.openid.appauth.AuthorizationServiceConfiguration
import net.openid.appauth.ResponseTypeValues
import net.openid.appauth.browser.BrowserMatcher

private const val SITE = "https://chalker.hoareau-marion.eu"
private const val ISSUER = "https://auth.hoareau-marion.eu/realms/milkyway"
private const val CLIENT = "chalker-android"

private fun Activity.column(build: LinearLayout.() -> Unit) = setContentView(ScrollView(this).apply {
    fitsSystemWindows = true
    addView(LinearLayout(context).apply { orientation = LinearLayout.VERTICAL; setPadding(40, 40, 40, 40); build() })
})
private fun LinearLayout.text(value: String, size: Float = 16f) =
    TextView(context).apply { text = value; textSize = size; setPadding(0, 16, 0, 8) }.also { addView(it) }
private fun LinearLayout.button(label: String, click: (View) -> Unit) =
    Button(context).apply { text = label; isAllCaps = false; setOnClickListener(click) }.also { addView(it) }

/** Every question of #1035 has its button here, and the answers are logged at the bottom. */
class PanelActivity : Activity() {
    private lateinit var log: TextView
    private lateinit var state: TextView
    private var twa: TwaLauncher? = null
    private var auth: AuthorizationService? = null
    private val handler = Handler(Looper.getMainLooper())
    private val refresh = object : Runnable {
        override fun run() {
            state.text = listOf("Android ${Build.VERSION.RELEASE} (${Build.VERSION.SDK_INT}), ${Build.MANUFACTURER} ${Build.MODEL}",
                "Alarme exacte : ${if (Rest.exact(this@PanelActivity)) "autorisée" else "refusée"}",
                "Live Update : ${Rest.promotionAllowed(this@PanelActivity)}",
                if (Rest.active(this@PanelActivity)) "Repos : ${Rest.clock(Rest.left(this@PanelActivity))}" else "Aucun repos").joinToString("\n")
            log.text = Rest.logs(this@PanelActivity)
            handler.postDelayed(this, 500)
        }
    }

    override fun onCreate(saved: Bundle?) {
        super.onCreate(saved)
        column {
            text("Prototype Chalker", 24f)
            state = text("")
            text("1. Le site dans l'app", 20f)
            for (b in browsers()) button("Ouvrir Chalker avec ${name(b)}") { site(b) }
            text("2. Le minuteur", 20f)
            if (Build.VERSION.SDK_INT >= 33) button("Autoriser les notifications") { requestPermissions(arrayOf(android.Manifest.permission.POST_NOTIFICATIONS), 1) }
            if (Build.VERSION.SDK_INT >= 31) button("Autoriser l'alarme exacte") {
                startActivity(Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM, Uri.parse("package:$packageName")))
            }
            val service = CheckBox(context).apply { text = "Avec un service (barre animée)" }.also { addView(it) }
            for (s in listOf(15L, 90L, 180L, 600L)) button("Repos de ${Rest.clock(s * 1000)}") { Rest.start(this@PanelActivity, s, service.isChecked) }
            text("3. La connexion", 20f)
            for (b in browsers()) button("Se connecter avec ${name(b)}") { signIn(b) }
            text("Journal", 20f)
            button("Partager le journal") {
                startActivity(Intent.createChooser(Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, "${state.text}\n\n${log.text}"), null))
            }
            log = text("", 12f)
        }
    }

    override fun onStart() { super.onStart(); handler.post(refresh) }
    override fun onStop() { super.onStop(); handler.removeCallbacks(refresh) }
    override fun onDestroy() { super.onDestroy(); twa?.destroy(); auth?.dispose() }

    private fun browsers() = packageManager.queryIntentServices(Intent("android.support.customtabs.action.CustomTabsService"), 0)
        .map { it.serviceInfo.packageName }.distinct()
    private fun name(b: String) = packageManager.getApplicationLabel(packageManager.getApplicationInfo(b, 0)).toString()
    private fun version(b: String) = packageManager.getPackageInfo(b, 0).versionName

    private fun site(b: String) {
        val declared = packageManager.queryIntentServices(Intent("android.support.customtabs.action.CustomTabsService")
            .addCategory("androidx.browser.trusted.category.TrustedWebActivities"), PackageManager.GET_RESOLVED_FILTER)
            .any { it.serviceInfo.packageName == b }
        Rest.log(this, "site avec ${name(b)} ${version(b)}, TWA ${if (declared) "annoncée" else "NON annoncée"}")
        twa?.destroy()
        twa = TwaLauncher(this, b).also { it.launch(TrustedWebActivityIntentBuilder(Uri.parse("$SITE/")), null, null, null) }
    }

    private fun signIn(b: String) {
        Rest.log(this, "connexion avec ${name(b)}")
        val config = AuthorizationServiceConfiguration(Uri.parse("$ISSUER/protocol/openid-connect/auth"), Uri.parse("$ISSUER/protocol/openid-connect/token"))
        val request = AuthorizationRequest.Builder(config, CLIENT, ResponseTypeValues.CODE, Uri.parse("eu.hoareaumarion.chalker:/oauth")).setScope("openid profile").build()
        auth?.dispose()
        auth = AuthorizationService(this, AppAuthConfiguration.Builder().setBrowserMatcher(BrowserMatcher { it.packageName == b }).build())
        startActivityForResult(auth!!.getAuthorizationRequestIntent(request), 2)
    }

    @Deprecated("Enough for a prototype")
    override fun onActivityResult(code: Int, result: Int, data: Intent?) {
        super.onActivityResult(code, result, data)
        if (code != 2 || data == null) return
        val response = AuthorizationResponse.fromIntent(data)
            ?: return Rest.log(this, "connexion refusée : ${AuthorizationException.fromIntent(data)?.errorDescription ?: AuthorizationException.fromIntent(data)?.error}")
        auth!!.performTokenRequest(response.createTokenExchangeRequest()) { tokens, error ->
            // Never the token itself.
            Rest.log(this, if (tokens != null) "connecté, jeton reçu, renouvelable ${tokens.refreshToken != null}" else "jeton refusé : ${error?.errorDescription ?: error?.error}")
        }
    }
}

/** The native screen a page opens. */
class RunActivity : Activity() {
    private val handler = Handler(Looper.getMainLooper())
    private lateinit var time: TextView
    private val refresh = object : Runnable {
        override fun run() { time.text = Rest.clock(Rest.left(this@RunActivity)); handler.postDelayed(this, 200) }
    }

    override fun onCreate(saved: Bundle?) {
        super.onCreate(saved)
        column {
            text("Écran natif", 24f)
            time = text("", 64f)
            button("Pause") { Rest.pause(this@RunActivity) }
            button("Reprendre") { Rest.resume(this@RunActivity) }
            button("Revenir") { finish() }
        }
        if (saved == null) opened(intent)
    }

    override fun onNewIntent(intent: Intent) { super.onNewIntent(intent); opened(intent) }

    private fun opened(i: Intent) {
        val seconds = i.data?.getQueryParameter("seconds")?.toLongOrNull()?.coerceIn(5, 1800) ?: return
        Rest.log(this, "ouvert par une page, depuis ${referrer?.host ?: "inconnu"}")
        Rest.start(this, seconds, i.data?.getQueryParameter("service") == "1")
    }

    override fun onStart() { super.onStart(); handler.post(refresh) }
    override fun onStop() { super.onStop(); handler.removeCallbacks(refresh) }
}
