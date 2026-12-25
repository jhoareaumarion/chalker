package eu.hoareaumarion.chalker;

import android.media.AudioFocusRequest;
import android.media.AudioManager;
import android.os.Handler;
import android.os.Looper;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

/**
 * The music goes lower while the page beeps (src/run/musicLower.ts): the sounds of a WebView ask Android for nothing by
 * themselves. Off screen, RunNotification does it for its own beep.
 */
@CapacitorPlugin(name = "MusicLower")
public class MusicLower extends Plugin {

    /** Longer than the second between two beeps, in ms: the music stays low for a whole countdown. */
    private static final long HOLD = 1_300;

    private final Handler main = new Handler(Looper.getMainLooper());
    private final AudioFocusRequest focus = new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN_TRANSIENT_MAY_DUCK)
        .setAudioAttributes(RunNotification.SOUND)
        .setOnAudioFocusChangeListener(change -> {}, main) // the beeps go on without it
        .build();
    private final Runnable release = () -> audio().abandonAudioFocusRequest(focus);

    @PluginMethod
    public void forBeep(PluginCall call) {
        main.post(() -> {
            main.removeCallbacks(release);
            audio().requestAudioFocus(focus);
            main.postDelayed(release, HOLD);
            call.resolve();
        });
    }

    @Override
    protected void handleOnDestroy() {
        main.removeCallbacks(release);
        release.run();
    }

    private AudioManager audio() {
        return getContext().getSystemService(AudioManager.class);
    }
}
