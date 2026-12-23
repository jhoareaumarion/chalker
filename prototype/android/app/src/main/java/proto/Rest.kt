package proto

import android.app.AlarmManager
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import androidx.core.app.NotificationCompat
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlin.math.max

/** One rest, kept on the phone as an end time: nothing has to run for it to go on. */
object Rest {
    const val ONGOING = 1
    private const val ALERT = 2
    private const val RUN = "run"
    private const val END = "end"

    private fun prefs(c: Context) = c.getSharedPreferences("rest", Context.MODE_PRIVATE)
    private fun manager(c: Context) = c.getSystemService(NotificationManager::class.java)

    fun total(c: Context) = prefs(c).getLong("total", 0)
    /** The end in wall-clock time, 0 when paused or over. */
    fun endsAt(c: Context) = prefs(c).getLong("endsAt", 0)
    fun service(c: Context) = prefs(c).getBoolean("service", false)
    fun active(c: Context) = total(c) > 0
    fun left(c: Context): Long =
        if (endsAt(c) > 0) max(0, endsAt(c) - System.currentTimeMillis()) else prefs(c).getLong("left", 0)

    fun start(c: Context, seconds: Long, service: Boolean) {
        stop(c)
        manager(c).cancel(ALERT)
        prefs(c).edit().putLong("total", seconds * 1000).putLong("left", seconds * 1000).putBoolean("service", service).commit()
        log(c, "départ ${seconds}s, ${if (service) "service" else "alarme seule"}, alarme exacte ${if (exact(c)) "oui" else "NON"}")
        resume(c)
    }

    fun resume(c: Context) {
        if (!active(c) || endsAt(c) > 0) return
        val end = System.currentTimeMillis() + left(c)
        prefs(c).edit().putLong("endsAt", end).commit()
        val alarms = c.getSystemService(AlarmManager::class.java)
        // An alarm clock is not held back by Doze. Without the permission only an inexact alarm is left.
        if (exact(c)) alarms.setAlarmClock(AlarmManager.AlarmClockInfo(end, open(c)), send(c, "end"))
        else alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, end, send(c, "end"))
        show(c)
    }

    fun pause(c: Context) {
        if (!active(c) || endsAt(c) == 0L) return
        prefs(c).edit().putLong("left", left(c)).putLong("endsAt", 0).commit()
        c.getSystemService(AlarmManager::class.java).cancel(send(c, "end"))
        log(c, "pause, reste ${left(c) / 1000}s")
        show(c)
    }

    /** Called by the alarm and by the service: the first one counts. */
    @Synchronized
    fun end(c: Context, by: String) {
        val end = endsAt(c)
        if (end == 0L || System.currentTimeMillis() < end - 50) return
        log(c, "FIN par $by, écart ${System.currentTimeMillis() - end} ms")
        stop(c)
        channels(c)
        manager(c).notify(ALERT, NotificationCompat.Builder(c, END)
            .setSmallIcon(R.drawable.icon).setContentTitle("Repos terminé").setContentText("Back squat · série 3/5 · 5 × 80 kg")
            .setCategory(NotificationCompat.CATEGORY_ALARM).setPriority(NotificationCompat.PRIORITY_HIGH)
            .setContentIntent(open(c)).setAutoCancel(true).build())
    }

    fun stop(c: Context) {
        c.getSystemService(AlarmManager::class.java).cancel(send(c, "end"))
        prefs(c).edit().remove("total").remove("left").remove("endsAt").commit()
        c.stopService(Intent(c, TimerService::class.java))
        manager(c).cancel(ONGOING)
    }

    private fun show(c: Context) {
        if (service(c)) c.startForegroundService(Intent(c, TimerService::class.java))
        else manager(c).notify(ONGOING, ongoing(c).also { log(c, "affichée, promouvable ${promotable(it)}") })
    }

    fun refresh(c: Context) = manager(c).notify(ONGOING, ongoing(c))

    fun ongoing(c: Context): Notification {
        channels(c)
        val running = endsAt(c) > 0
        val done = (1000 * (total(c) - left(c)) / max(1, total(c))).toInt()
        val b = NotificationCompat.Builder(c, RUN)
            .setSmallIcon(R.drawable.icon).setColor(0xFFB5532A.toInt())
            .setContentTitle(if (running) "Repos" else "Repos en pause · ${clock(left(c))}")
            .setContentText("Ensuite : Back squat · série 3/5 · 5 × 80 kg")
            .setOngoing(true).setOnlyAlertOnce(true).setSilent(true).setRequestPromotedOngoing(true)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setCategory(NotificationCompat.CATEGORY_STOPWATCH)
            .setForegroundServiceBehavior(NotificationCompat.FOREGROUND_SERVICE_IMMEDIATE)
            .setStyle(NotificationCompat.ProgressStyle().setProgress(done)
                .addProgressSegment(NotificationCompat.ProgressStyle.Segment(1000)))
            .setContentIntent(open(c))
            .addAction(0, if (running) "Pause" else "Reprendre", send(c, if (running) "pause" else "resume"))
            .addAction(0, "Arrêter", send(c, "stop"))
        // The system draws the countdown by itself.
        if (running) b.setWhen(endsAt(c)).setShowWhen(true).setUsesChronometer(true).setChronometerCountDown(true)
        else b.setShowWhen(false).setShortCriticalText("Pause")
        return b.build()
    }

    fun exact(c: Context) = Build.VERSION.SDK_INT < 31 || c.getSystemService(AlarmManager::class.java).canScheduleExactAlarms()
    fun promotable(n: Notification) = if (Build.VERSION.SDK_INT >= 36) n.hasPromotableCharacteristics().toString() else "avant Android 16"
    fun promotionAllowed(c: Context) = if (Build.VERSION.SDK_INT >= 36) manager(c).canPostPromotedNotifications().toString() else "avant Android 16"
    fun clock(ms: Long) = ((ms + 999) / 1000).let { "%d:%02d".format(it / 60, it % 60) }

    private fun channels(c: Context) = manager(c).createNotificationChannels(listOf(
        NotificationChannel(RUN, "Séance en cours", NotificationManager.IMPORTANCE_DEFAULT).apply { setSound(null, null) },
        NotificationChannel(END, "Fin du minuteur", NotificationManager.IMPORTANCE_HIGH).apply {
            enableVibration(true)
            vibrationPattern = longArrayOf(0, 300, 150, 300)
        }))

    private fun send(c: Context, action: String) = PendingIntent.getBroadcast(c, 0,
        Intent(c, TimerReceiver::class.java).setAction(action), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
    private fun open(c: Context) = PendingIntent.getActivity(c, 0, Intent(c, RunActivity::class.java), PendingIntent.FLAG_IMMUTABLE)

    fun log(c: Context, line: String) {
        android.util.Log.i("chalker-proto", line)
        val at = SimpleDateFormat("HH:mm:ss", Locale.FRANCE).format(Date())
        val p = c.getSharedPreferences("log", Context.MODE_PRIVATE)
        p.edit().putString("log", ("$at  $line\n" + p.getString("log", "")).take(6000)).commit()
    }
    fun logs(c: Context): String = c.getSharedPreferences("log", Context.MODE_PRIVATE).getString("log", "")!!
}

class TimerReceiver : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) = when (i.action) {
        "end" -> Rest.end(c, "alarme")
        "pause" -> Rest.pause(c)
        "resume" -> { Rest.log(c, "reprise"); Rest.resume(c) }
        "stop" -> { Rest.log(c, "arrêt"); Rest.stop(c) }
        else -> Unit
    }
}
