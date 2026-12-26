package eu.hoareaumarion.chalker;

import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Base64;
import androidx.activity.result.ActivityResultLauncher;
import androidx.browser.auth.AuthTabIntent;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.io.IOException;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * The account of the athlete, for src/account/. The sign-in page opens in the browser of the phone, over the app, never in
 * a page of the app, which could read the password. No token is given to the page nor written to the log.
 */
@CapacitorPlugin(name = "Account")
public class Account extends Plugin {

    /** A body that nobody reads any more is closed after this long, in milliseconds. */
    private static final long UNREAD = 60_000;
    /** The time a browser needs to give the return address after its page has closed. */
    private static final long LATE = 500;
    private static final int PIECE = 256 * 1024;

    /** An address of Chalker that is being read. Its own lock is held while the network is waited for. */
    private static final class Reading {

        HttpURLConnection connection;
        InputStream body;
        Runnable unread;
        volatile boolean closed;
    }

    private interface Work {
        JSObject run() throws Homelab.Refused, IOException;
    }

    private static Homelab shared;

    /** One for the app, whatever Android does with its screen, and without a screen at all: two would renew the same token. */
    static synchronized Homelab homelab(Context context) {
        if (shared == null) {
            shared = new Homelab(
                BuildConfig.ISSUER,
                BuildConfig.SITE,
                context.getPackageName() + ":/signin",
                new KeptSecret(context.getApplicationContext(), "chalker-account"),
                SystemClock::elapsedRealtime
            );
        }
        return shared;
    }

    private final ExecutorService threads = Executors.newCachedThreadPool(); // each may wait for the network
    private final Handler main = new Handler(Looper.getMainLooper());
    private final Map<Integer, Reading> readings = new HashMap<>();
    private Homelab homelab;
    private ActivityResultLauncher<Intent> tab;

    // On the main thread only.
    /** The page of the app that waits for the end of the sign-in; none when Android loaded it again meanwhile. */
    private PluginCall signIn;
    private boolean pageIsOpen;
    private boolean resumed;

    @Override
    public void load() {
        homelab = homelab(getContext());
        homelab.tell(() -> notifyListeners("changed", signedIn()));
        // Also when Android stopped the app behind the sign-in page: the answer comes here once it is back.
        tab = AuthTabIntent.registerActivityResultLauncher(getActivity(), result -> {
            if (result.resultCode == AuthTabIntent.RESULT_OK && result.resultUri != null) returned(result.resultUri.toString());
        });
        returnedIn(getActivity().getIntent());
    }

    @Override
    protected void handleOnNewIntent(Intent intent) {
        returnedIn(intent);
    }

    private void returnedIn(Intent intent) {
        String address = intent.getStringExtra(SignInReturnActivity.ADDRESS);
        intent.removeExtra(SignInReturnActivity.ADDRESS);
        if (address != null) returned(address);
    }

    @Override
    protected void handleOnPause() {
        resumed = false;
    }

    /** Back on the app without a return address: the page was left. A browser may say so before it has even opened. */
    @Override
    protected void handleOnResume() {
        resumed = true;
        leftUnlessItComes();
    }

    private void leftUnlessItComes() {
        if (!pageIsOpen) return;
        main.postDelayed(() -> {
            if (!pageIsOpen || !resumed) return;
            pageIsOpen = false;
            PluginCall waiting = signIn;
            signIn = null;
            threads.execute(() -> {
                homelab.giveUp();
                if (waiting != null) waiting.resolve(new JSObject().put("result", "left"));
            });
        }, LATE);
    }

    @Override
    protected void handleOnDestroy() {
        main.removeCallbacksAndMessages(null);
        closeAll();
        threads.shutdown(); // what has started ends
    }

    @PluginMethod
    public void open(PluginCall call) {
        closeAll();
        run(call, this::signedIn);
    }

    private JSObject signedIn() {
        String name = homelab.name();
        return name == null ? new JSObject() : new JSObject().put("name", name);
    }

    @PluginMethod
    public void signIn(PluginCall call) {
        boolean another = Boolean.TRUE.equals(call.getBoolean("another", false));
        run(call, () -> {
            if (!another && homelab.name() != null) return new JSObject().put("result", "signed-in").put("name", homelab.name());
            Uri page = Uri.parse(homelab.begin(another));
            main.post(() -> {
                if (signIn != null) signIn.resolve(new JSObject().put("result", "left")); // pressed twice
                signIn = call;
                pageIsOpen = true;
                try {
                    new AuthTabIntent.Builder().build().launch(tab, page, getContext().getPackageName());
                } catch (ActivityNotFoundException noBrowser) {
                    pageIsOpen = false;
                    signIn = null;
                    call.reject("No browser", Homelab.Problem.UNAVAILABLE.code);
                }
            });
            return null;
        });
    }

    /** On the main thread, with what a browser or any other application gave. */
    private void returned(String address) {
        pageIsOpen = false;
        threads.execute(() -> {
            JSObject end = null;
            Homelab.Problem problem = null;
            try {
                Homelab.Ended ended = homelab.finish(address);
                switch (ended.end()) {
                    case SIGNED_IN -> end = new JSObject().put("result", "signed-in").put("name", ended.name());
                    case REFUSED -> end = new JSObject().put("result", "refused").put("name", ended.name());
                    case LEFT -> end = new JSObject().put("result", "left");
                    case NOT_OURS -> {
                        // Whoever sent it, the app is now in front of the sign-in page.
                        main.post(() -> {
                            pageIsOpen = signIn != null;
                            if (resumed) leftUnlessItComes();
                        });
                        return;
                    }
                }
            } catch (Homelab.Refused refused) {
                problem = refused.problem;
            } catch (RuntimeException unforeseen) {
                problem = Homelab.Problem.UNAVAILABLE;
            }
            JSObject answer = end;
            Homelab.Problem failure = problem;
            main.post(() -> {
                PluginCall waiting = signIn;
                signIn = null;
                if (waiting == null) return;
                if (failure == null) waiting.resolve(answer);
                else waiting.reject(failure.code, failure.code);
            });
        });
    }

    @PluginMethod
    public void signOut(PluginCall call) {
        run(call, () -> {
            threads.execute(homelab.signOut());
            return new JSObject();
        });
    }

    /** The home page of the site, or « À envoyer » with `page` "outbox": the page of the app names no address. */
    @PluginMethod
    public void openSite(PluginCall call) {
        String path = "outbox".equals(call.getString("page")) ? "/outbox" : "";
        try {
            getActivity().startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(BuildConfig.SITE + path)));
            call.resolve();
        } catch (ActivityNotFoundException noBrowser) {
            call.reject("No browser", Homelab.Problem.UNAVAILABLE.code);
        }
    }

    /** Sends a JSON text to one of the addresses of {@link Posts.To}, named by `to`. */
    @PluginMethod
    public void post(PluginCall call) {
        String to = call.getString("to", "");
        String body = call.getString("body", "");
        run(call, () -> {
            Posts.Answer answer = Posts.send(homelab, Posts.To.of(to), body);
            return new JSObject().put("status", answer.status()).put("body", answer.body());
        });
    }

    /** The versions of the app and of Android, and the model of the phone, for a bug report (#1134). */
    @PluginMethod
    public void about(PluginCall call) {
        String model = Build.MODEL.startsWith(Build.MANUFACTURER) ? Build.MODEL : Build.MANUFACTURER + " " + Build.MODEL;
        call.resolve(new JSObject().put("app", BuildConfig.VERSION_NAME).put("android", Build.VERSION.RELEASE).put("model", model));
    }

    @PluginMethod
    public void request(PluginCall call) {
        int id = call.getInt("id", 0);
        String path = call.getString("path", "");
        Reading reading = new Reading();
        synchronized (readings) {
            readings.put(id, reading);
        }
        run(call, () -> {
            boolean open = false;
            try {
                HttpURLConnection connection = homelab.get(path);
                reading.connection = connection;
                // Closed while it was waited for.
                if (reading.closed) connection.disconnect();
                int status = connection.getResponseCode();
                reading.body = status < 400 ? connection.getInputStream() : connection.getErrorStream();
                String type = connection.getContentType();
                closeWhenUnread(id, reading);
                open = true;
                return new JSObject().put("id", id).put("status", status).put("type", type == null ? "" : type);
            } finally {
                if (!open) close(id);
            }
        });
    }

    @PluginMethod
    public void read(PluginCall call) {
        int id = call.getInt("id", 0);
        Reading reading;
        synchronized (readings) {
            reading = readings.get(id);
        }
        run(call, () -> {
            if (reading == null) throw new Homelab.Refused(Homelab.Problem.OFFLINE); // closed: nobody read it for a minute
            main.removeCallbacks(reading.unread);
            byte[] piece = new byte[PIECE];
            int size = 0;
            boolean cut = true;
            try {
                if (reading.body != null) {
                    // Full pieces: the network gives a few kilobytes at a time, and each call of the page has a cost.
                    for (int more; size < PIECE && (more = reading.body.read(piece, size, PIECE - size)) != -1; ) size += more;
                }
                cut = false;
            } catch (IOException gone) {
                throw new Homelab.Refused(Homelab.Problem.OFFLINE); // it answered, then stopped
            } finally {
                if (cut || size == 0) close(id);
            }
            if (size == 0) return new JSObject();
            closeWhenUnread(id, reading);
            return new JSObject().put("piece", Base64.encodeToString(piece, 0, size, Base64.NO_WRAP));
        });
    }

    @PluginMethod
    public void close(PluginCall call) {
        close(call.getInt("id", 0));
        call.resolve();
    }

    private void closeWhenUnread(int id, Reading reading) {
        reading.unread = () -> close(id);
        main.postDelayed(reading.unread, UNREAD);
    }

    private void close(int id) {
        Reading reading;
        synchronized (readings) {
            reading = readings.remove(id);
        }
        if (reading == null) return;
        reading.closed = true;
        if (reading.unread != null) main.removeCallbacks(reading.unread);
        HttpURLConnection connection = reading.connection;
        if (connection != null) threads.execute(connection::disconnect); // the main thread may not use the network
    }

    private void closeAll() {
        Integer[] all;
        synchronized (readings) {
            all = readings.keySet().toArray(new Integer[0]);
        }
        for (int id : all) close(id);
    }

    /** Nothing to answer yet when the work gives null. */
    private void run(PluginCall call, Work work) {
        threads.execute(() -> {
            try {
                JSObject answer = work.run();
                if (answer != null) call.resolve(answer);
            } catch (Homelab.Refused refused) {
                call.reject(refused.problem.code, refused.problem.code);
            } catch (IOException | RuntimeException failure) {
                // Its message may quote what was sent.
                call.reject(failure.getClass().getSimpleName(), Homelab.Problem.UNAVAILABLE.code);
            }
        });
    }
}
