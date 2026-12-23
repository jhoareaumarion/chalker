package eu.hoareaumarion.chalker.proto

import android.Manifest
import android.app.Activity
import android.content.Intent
import android.os.Build
import androidx.activity.result.ActivityResult
import com.getcapacitor.JSObject
import com.getcapacitor.PermissionState
import com.getcapacitor.Plugin
import com.getcapacitor.PluginCall
import com.getcapacitor.PluginMethod
import com.getcapacitor.annotation.ActivityCallback
import com.getcapacitor.annotation.CapacitorPlugin
import com.getcapacitor.annotation.Permission
import com.getcapacitor.annotation.PermissionCallback

/** What the page asks of the phone: the rest timer, and a file saved where the athlete chooses. */
@CapacitorPlugin(name = "Proto", permissions = [Permission(alias = "notifications", strings = [Manifest.permission.POST_NOTIFICATIONS])])
class ProtoPlugin : Plugin() {
    @PluginMethod
    fun startRest(call: PluginCall) {
        if (Build.VERSION.SDK_INT >= 33 && getPermissionState("notifications") != PermissionState.GRANTED)
            requestPermissionForAlias("notifications", call, "afterPermission")
        else afterPermission(call)
    }

    /** Refused, the rest still runs: only its notification is missing. */
    @PermissionCallback
    private fun afterPermission(call: PluginCall) {
        Rest.start(context, call.getInt("seconds", 90)!!.toLong())
        call.resolve(state())
    }

    @PluginMethod fun pauseRest(call: PluginCall) { Rest.pause(context); call.resolve(state()) }
    @PluginMethod fun resumeRest(call: PluginCall) { Rest.resume(context); call.resolve(state()) }
    @PluginMethod fun stopRest(call: PluginCall) { Rest.stop(context); call.resolve(state()) }
    @PluginMethod fun restState(call: PluginCall) = call.resolve(state())

    private fun state() = JSObject()
        .put("total", Rest.total(context)).put("left", Rest.left(context)).put("running", Rest.endsAt(context) > 0)
        .put("log", Rest.logs(context))
        .put("phone", "${Build.MANUFACTURER} ${Build.MODEL}, Android ${Build.VERSION.RELEASE}")

    @PluginMethod
    fun saveFile(call: PluginCall) = startActivityForResult(call,
        Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
            .setType("application/octet-stream").putExtra(Intent.EXTRA_TITLE, call.getString("name")), "fileChosen")

    @ActivityCallback
    private fun fileChosen(call: PluginCall?, result: ActivityResult) {
        if (call == null) return
        val uri = result.data?.data
        if (result.resultCode != Activity.RESULT_OK || uri == null) return call.resolve(JSObject().put("saved", false))
        try {
            context.contentResolver.openOutputStream(uri, "wt")!!.use { it.write(call.getString("text")!!.toByteArray()) }
            call.resolve(JSObject().put("saved", true))
        } catch (e: Exception) {
            call.reject("Le fichier n’a pas pu être écrit.", e)
        }
    }
}
