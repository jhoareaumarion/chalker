package eu.hoareaumarion.chalker.proto

import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import androidx.core.app.ServiceCompat

/** Keeps the phone awake during a rest, to move the progress bar and to end it on time without an exact alarm. */
class TimerService : Service() {
    private val handler = Handler(Looper.getMainLooper())
    private var lock: PowerManager.WakeLock? = null
    private val tick = object : Runnable {
        override fun run() {
            if (Rest.endsAt(this@TimerService) == 0L) return
            if (Rest.left(this@TimerService) == 0L) return Rest.end(this@TimerService)
            Rest.refresh(this@TimerService)
            handler.postDelayed(this, minOf(1000, Rest.left(this@TimerService)))
        }
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val type = if (Build.VERSION.SDK_INT >= 34) ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE else 0
        ServiceCompat.startForeground(this, Rest.ONGOING, Rest.ongoing(this), type)
        if (intent == null) Rest.log(this, "service relancé par Android")
        handler.removeCallbacks(tick)
        release()
        if (Rest.total(this) == 0L) { stopSelf(); return START_NOT_STICKY }
        if (Rest.endsAt(this) > 0) {
            lock = getSystemService(PowerManager::class.java).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "chalker:rest")
                .apply { acquire(Rest.left(this@TimerService) + 5000) }
            handler.post(tick)
        }
        return START_STICKY
    }

    private fun release() { lock?.takeIf { it.isHeld }?.release(); lock = null }

    override fun onDestroy() {
        handler.removeCallbacks(tick)
        release()
    }
}
