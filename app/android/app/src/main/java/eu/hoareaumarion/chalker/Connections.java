package eu.hoareaumarion.chalker;

import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import androidx.activity.result.ActivityResultLauncher;
import androidx.browser.auth.AuthTabIntent;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import java.util.HashMap;
import java.util.Iterator;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.function.Supplier;

/**
 * The connections to Polar and Withings, for src/connections/. The page of a brand opens in the browser of the phone, over
 * the app, as that of the sign-in to Chalker (Account.java). No token is given to the page nor written to the log.
 */
@CapacitorPlugin(name = "Connections")
public class Connections extends Plugin {

    /** The time a browser needs to give the return address after its page has closed. */
    private static final long LATE = 500;

    private interface Work {
        JSObject run() throws BrandAccess.Refused;
    }

    private static BrandAccess shared;

    /** One for the app, with or without a screen: two would renew the same access. */
    static synchronized BrandAccess access(Context context) {
        if (shared == null) {
            Context app = context.getApplicationContext();
            shared = new BrandAccess(
                Account.homelab(app),
                Map.of(BrandAccess.Brand.POLAR, BuildConfig.POLAR, BrandAccess.Brand.WITHINGS, BuildConfig.WITHINGS),
                BuildConfig.SITE,
                app.getPackageName(),
                Map.of(
                    BrandAccess.Brand.POLAR,
                    new KeptSecret(app, "chalker-polar"),
                    BrandAccess.Brand.WITHINGS,
                    new KeptSecret(app, "chalker-withings")
                ),
                new KeptSecret(app, "chalker-connecting"),
                System::currentTimeMillis,
                () -> RenewalWorker.soon(app)
            );
        }
        return shared;
    }

    private final ExecutorService threads = Executors.newCachedThreadPool(); // each may wait for the network
    private final Handler main = new Handler(Looper.getMainLooper());
    private BrandAccess access;
    private ActivityResultLauncher<Intent> tab;

    // On the main thread only.
    /** The page of the app that waits for the end of the sign-in; none when Android loaded it again meanwhile. */
    private PluginCall connect;
    private boolean pageIsOpen;
    private boolean returned;
    private boolean resumed;

    @Override
    public void load() {
        access = access(getContext());
        access.tell(() -> notifyListeners("changed", states()));
        // Also when Android stopped the app behind the page: the answer comes here once it is back.
        tab = AuthTabIntent.registerActivityResultLauncher(getActivity(), result -> {
            if (result.resultCode == AuthTabIntent.RESULT_OK && result.resultUri != null) returned(result.resultUri.toString());
        });
        returnedIn(getActivity().getIntent());
        // The app comes back without an address: the page was left while the app was stopped.
        threads.execute(() -> {
            boolean waiting = access.asked() != null;
            main.post(() -> {
                if (!waiting || returned) return;
                pageIsOpen = true;
                if (resumed) leftUnlessItComes();
            });
        });
    }

    @Override
    protected void handleOnNewIntent(Intent intent) {
        returnedIn(intent);
    }

    private void returnedIn(Intent intent) {
        String address = intent.getStringExtra(SignInReturnActivity.CONNECTED);
        intent.removeExtra(SignInReturnActivity.CONNECTED);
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
            PluginCall waiting = connect;
            connect = null;
            threads.execute(() -> {
                BrandAccess.Brand brand = access.asked();
                access.giveUp();
                if (brand != null) end(waiting, brand, "left", null);
            });
        }, LATE);
    }

    @Override
    protected void handleOnDestroy() {
        main.removeCallbacksAndMessages(null);
        threads.shutdown(); // what has started ends
    }

    @PluginMethod
    public void open(PluginCall call) {
        run(call, this::states);
    }

    private JSObject states() {
        JSObject all = new JSObject();
        for (BrandAccess.Brand one : BrandAccess.Brand.values()) all.put(one.code, access.state(one).code);
        return all;
    }

    @PluginMethod
    public void connect(PluginCall call) {
        run(call, () -> {
            BrandAccess.Brand brand = brand(call);
            Uri page = Uri.parse(access.begin(brand));
            main.post(() -> {
                if (connect != null) connect.resolve(new JSObject().put("result", "left")); // pressed twice
                connect = call;
                pageIsOpen = true;
                try {
                    new AuthTabIntent.Builder().build().launch(tab, page, getContext().getPackageName());
                } catch (ActivityNotFoundException noBrowser) {
                    pageIsOpen = false;
                    connect = null;
                    call.reject("No browser", BrandAccess.Problem.UNAVAILABLE.code);
                }
            });
            return null;
        });
    }

    /** On the main thread, with what a browser or any other application gave. */
    private void returned(String address) {
        returned = true;
        pageIsOpen = false;
        threads.execute(() -> {
            BrandAccess.Ended ended = access.finish(address);
            if (ended.end() == BrandAccess.End.NOT_OURS) {
                // Whoever sent it, the app is now in front of the page of the brand.
                boolean waiting = access.asked() != null;
                main.post(() -> {
                    pageIsOpen = waiting;
                    if (resumed) leftUnlessItComes();
                });
                return;
            }
            main.post(() -> {
                PluginCall waiting = connect;
                connect = null;
                switch (ended.end()) {
                    case CONNECTED -> end(waiting, ended.brand(), "connected", null);
                    case DENIED -> end(waiting, ended.brand(), "denied", null);
                    default -> end(waiting, ended.brand(), null, ended.problem().code);
                }
            });
        });
    }

    /** To the page that waits, or to the next one that listens when Android stopped the app meanwhile. */
    private void end(PluginCall waiting, BrandAccess.Brand brand, String result, String problem) {
        if (waiting == null) {
            JSObject ended = new JSObject().put("brand", brand.code);
            notifyListeners("ended", problem == null ? ended.put("result", result) : ended.put("problem", problem), true);
        } else if (problem == null) waiting.resolve(new JSObject().put("result", result));
        else waiting.reject(problem, problem);
    }

    /** `brand`, `path` and `fields`: BrandAccess says which. */
    @PluginMethod
    public void ask(PluginCall call) {
        run(call, () -> {
            JSObject given = call.getObject("fields", new JSObject());
            Map<String, String> fields = new HashMap<>();
            for (Iterator<String> names = given.keys(); names.hasNext(); ) {
                String name = names.next();
                fields.put(name, given.optString(name));
            }
            BrandAccess.Answer answer = access.ask(brand(call), call.getString("path", ""), fields);
            return new JSObject().put("status", answer.status()).put("body", answer.body());
        });
    }

    /** Ends once the brand has answered: the screen says whether it was told. */
    @PluginMethod
    public void disconnect(PluginCall call) {
        run(call, () -> new JSObject().put("withdrawal", access.disconnect(brand(call)).get().code));
    }

    /** All of them, for the erasing of everything. The brands are told apart, as Keycloak is by Account.signOut. */
    @PluginMethod
    public void forget(PluginCall call) {
        run(call, () -> {
            RuntimeException kept = null;
            for (BrandAccess.Brand one : BrandAccess.Brand.values()) {
                try {
                    Supplier<BrandAccess.Withdrawal> telling = access.disconnect(one);
                    threads.execute(telling::get);
                } catch (RuntimeException failure) {
                    kept = failure;
                }
            }
            if (kept != null) throw kept;
            return new JSObject();
        });
    }

    private static BrandAccess.Brand brand(PluginCall call) {
        return BrandAccess.Brand.of(call.getString("brand", ""));
    }

    /** Nothing to answer yet when the work gives null. */
    private void run(PluginCall call, Work work) {
        threads.execute(() -> {
            try {
                JSObject answer = work.run();
                if (answer != null) call.resolve(answer);
            } catch (BrandAccess.Refused refused) {
                call.reject(refused.problem.code, refused.problem.code);
            } catch (RuntimeException failure) {
                // Its message may quote what was sent.
                call.reject(failure.getClass().getSimpleName(), BrandAccess.Problem.UNAVAILABLE.code);
            }
        });
    }
}
