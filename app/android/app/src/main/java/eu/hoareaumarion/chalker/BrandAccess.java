package eu.hoareaumarion.chalker;

import java.io.IOException;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.nio.charset.StandardCharsets;
import java.util.EnumMap;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.function.LongSupplier;
import java.util.function.Supplier;
import java.util.function.UnaryOperator;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * The accesses to Polar and Withings (ADR 0069, docs/reference/connections-of-the-app.md): signing in through the relay of
 * Chalker, renewing the access of Withings, reading, disconnecting. It needs no screen, and nothing here is ever written to
 * the log. The tokens go to their brand, and to the relay for a renewal: no result of a method holds one. Every call may
 * wait for the network.
 */
final class BrandAccess {

    /** The names are those of src/connections/phone.ts, and of the addresses of the relay. */
    enum Brand {
        POLAR("polar"),
        WITHINGS("withings");

        final String code;

        Brand(String code) {
            this.code = code;
        }

        static Brand of(String code) {
            for (Brand one : values()) if (one.code.equals(code)) return one;
            throw new IllegalArgumentException("Not a brand");
        }
    }

    enum State {
        NONE("none"),
        CONNECTED("connected"),
        /** The access of Withings waits for a sign-in to Chalker. */
        PAUSED("paused"),
        /** The brand takes the access no more: only the athlete can connect again. */
        LOST("lost");

        final String code;

        State(String code) {
            this.code = code;
        }
    }

    /** Why something could not be done. */
    enum Problem {
        OFFLINE("offline"),
        UNAVAILABLE("unavailable"),
        // Connecting: the sign-in to Chalker.
        SIGNED_OUT("signed-out"),
        NOT_MEMBER("not-member"),
        UNKNOWN_ATHLETE("unknown-athlete"),
        // Reading.
        PAUSED("paused"),
        LOST("lost"),
        NOT_CONNECTED("not-connected");

        final String code;

        Problem(String code) {
            this.code = code;
        }
    }

    /** Where an access is kept from one opening of the app to the next, unreadable to anything else. */
    interface Kept extends Homelab.Kept {
        /**
         * For the only access that still works: as {@link #write} over what is there, except that a failure leaves it.
         *
         * @return whether the new text can be read back
         */
        boolean replace(String text);
    }

    static final class Refused extends Exception {

        final Problem problem;

        Refused(Problem problem) {
            super(problem.code);
            this.problem = problem;
        }
    }

    enum End {
        CONNECTED,
        /** On the page of the brand. */
        DENIED,
        FAILED,
        /** The address answers no sign-in that is under way: another application may have sent it. */
        NOT_OURS,
    }

    /** @param problem of FAILED only */
    record Ended(End end, Brand brand, Problem problem) {}

    /** What a brand answered, with any status. */
    record Answer(int status, String body) {}

    /** Whether the brand was told of a disconnection. The phone has forgotten the access in every case. */
    enum Withdrawal {
        DONE("done"),
        OFFLINE("offline"),
        FAILED("failed"),
        /** The athlete does it at the brand: Withings asks for the secret of our application. */
        BY_HAND("by-hand");

        final String code;

        Withdrawal(String code) {
            this.code = code;
        }
    }

    /** The page of a brand that is open. It is kept, since Android may stop the app meanwhile. */
    private record Asked(Brand brand, String state, String proof) {}

    /**
     * @param access null once it is lost for good
     * @param renewal Withings only
     * @param ends by the clock of the phone, in milliseconds: only a hint, since the clock may be wrong. The brand decides.
     * @param registered Polar only: it gives nothing before
     */
    private record Tokens(String user, String access, String renewal, long ends, boolean registered, boolean paused, boolean lost) {
        Tokens withRegistered() {
            return new Tokens(user, access, renewal, ends, true, paused, lost);
        }

        Tokens withPaused() {
            return new Tokens(user, access, renewal, ends, registered, true, lost);
        }

        Tokens withLost(boolean lost) {
            return new Tokens(user, access, renewal, ends, registered, paused, lost);
        }

        Tokens withEnded() {
            return new Tokens(user, access, renewal, 0, registered, paused, lost);
        }

        Tokens withoutAny() {
            return new Tokens(user, null, null, 0, registered, false, true);
        }

        State state() {
            return lost ? State.LOST : paused ? State.PAUSED : State.CONNECTED;
        }
    }

    /** An app that is connected. Its own lock is held while its access is renewed, and taken before that of BrandAccess. */
    private static final class Connection {

        final Brand brand;
        /** What is kept on the phone, never anything newer. */
        volatile Tokens tokens;
        /** The brand no longer takes this one, even if the phone could not keep that it has ended. */
        String refused;

        Connection(Brand brand, Tokens tokens) {
            this.brand = brand;
            this.tokens = tokens;
        }
    }

    /** What the page may read of a brand, and with which fields: nothing else leaves with a token. */
    private record Readable(Brand brand, String path, Map<String, String> fields) {}

    private static final String DAY = "\\d{4}-\\d{2}-\\d{2}";
    private static final String TIME = "\\d{1,10}";
    private static final List<Readable> READABLE = List.of(
        // Workouts, never their route (ADR 0061).
        new Readable(Brand.POLAR, "/v3/exercises(/[A-Za-z0-9_-]{1,64})?", Map.of("samples", "true|false", "zones", "true|false")),
        new Readable(Brand.POLAR, "/v3/users/(sleep|nightly-recharge)(/" + DAY + ")?", Map.of()),
        new Readable(
            Brand.WITHINGS,
            "/measure",
            Map.of("meastypes", "\\d{1,3}(,\\d{1,3}){0,19}", "category", "1", "startdate", TIME, "enddate", TIME, "lastupdate", TIME, "offset", TIME)
        )
    );

    /** An access is renewed this long before its end, in milliseconds. */
    private static final long MARGIN = 60_000;
    private static final int LONGEST = 16 << 20;
    private static final int RELAY_LONGEST = 64 << 10;

    private final Homelab homelab;
    private final Map<Brand, String> servers;
    private final String consentStart;
    private final String app;
    private final Map<Brand, Kept> kept;
    private final Homelab.Kept keptAsked;
    private final LongSupplier clock;
    private final Runnable later;
    private volatile Runnable changed = () -> {};

    // Under the lock of this.
    private final Map<Brand, Connection> connections = new EnumMap<>(Brand.class);
    private boolean opened;
    private Asked asked;
    /** The sign-in whose tokens are being asked for. */
    private Asked exchanged;

    /**
     * @param servers the address of each brand
     * @param site that of Chalker: a consent page is not opened with less protection
     * @param app the scheme of the return address
     * @param clock that of the phone, in milliseconds
     * @param later plans {@link #renewIfDue} for when there is a network
     */
    BrandAccess(
        Homelab homelab,
        Map<Brand, String> servers,
        String site,
        String app,
        Map<Brand, Kept> kept,
        Homelab.Kept keptAsked,
        LongSupplier clock,
        Runnable later
    ) {
        this.homelab = homelab;
        this.servers = servers;
        this.consentStart = site.substring(0, site.indexOf("://") + 3);
        this.app = app;
        this.kept = kept;
        this.keptAsked = keptAsked;
        this.clock = clock;
        this.later = later;
    }

    /** Whether an address is the return of a brand, and not that of the sign-in to Chalker: they have the same scheme. */
    static boolean isReturn(String app, String address) {
        return address != null && address.split("[?#]", 2)[0].equals(returnAddress(app));
    }

    private static String returnAddress(String app) {
        return app + ":/connected";
    }

    /** Calls `changed` when a state may have changed. */
    void tell(Runnable changed) {
        this.changed = changed;
    }

    synchronized State state(Brand brand) {
        open();
        Connection one = connections.get(brand);
        return one == null ? State.NONE : one.tokens.state();
    }

    // Connecting.

    /** The address of the consent page. */
    String begin(Brand brand) throws Refused {
        String proof = Homelab.random();
        String page;
        String state;
        try {
            Homelab.Reply reply = relay(brand.code + "/sign-in", new JSONObject().put("proofHash", Homelab.base64(Homelab.sha256(proof))));
            if (reply.status() != 200) throw new Refused(Problem.UNAVAILABLE);
            JSONObject answer = reply.json();
            page = answer.optString("consentUrl");
            state = answer.optString("state");
        } catch (Homelab.Refused refused) {
            throw new Refused(ofTheSignIn(refused.problem));
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
        // The browser is given an address of the web and nothing else, such as that of another application.
        if (!page.startsWith(consentStart) || state.isEmpty()) throw new Refused(Problem.UNAVAILABLE);
        synchronized (this) {
            open();
            asked = new Asked(brand, state, proof);
            keepAsked();
        }
        return page;
    }

    /** The brand whose page is open, or null. */
    synchronized Brand asked() {
        open();
        return asked == null ? null : asked.brand;
    }

    /** The page of the brand was closed: what it could still send back is refused. */
    synchronized void giveUp() {
        open();
        asked = null;
        keepAsked();
    }

    /** What the relay sent back, to the return address. */
    Ended finish(String address) {
        Map<String, String> answer = Homelab.answerIn(returnAddress(app), address);
        Asked mine;
        synchronized (this) {
            open();
            mine = asked;
            if (answer == null || mine == null || !Homelab.same(mine.state, answer.get("state"))) return new Ended(End.NOT_OURS, null, null);
            asked = null; // once
            exchanged = mine;
            keepAsked();
        }
        String error = answer.get("error");
        if ("denied".equals(error)) return new Ended(End.DENIED, mine.brand, null);
        String code = answer.get("code");
        try {
            if (error != null || code == null) throw new Refused(Problem.UNAVAILABLE);
            Tokens tokens = exchange(mine, code);
            Connection made = new Connection(mine.brand, tokens);
            synchronized (this) {
                if (exchanged != mine) throw new Refused(Problem.UNAVAILABLE); // disconnected meanwhile
                Kept place = kept.get(mine.brand);
                String text = written(tokens);
                if (place.replace(text) || (place.write(text) && text.equals(place.read()))) connections.put(mine.brand, made);
                else connections.remove(mine.brand); // the phone keeps nothing any more
            }
            changed.run();
            if (state(mine.brand) == State.NONE) throw new Refused(Problem.UNAVAILABLE);
            try {
                // At once: Polar gives only the workouts that arrive after it.
                if (mine.brand == Brand.POLAR) register(made);
            } catch (Refused another) {
                // the next reading does it
            }
            return new Ended(End.CONNECTED, mine.brand, null);
        } catch (Refused refused) {
            return new Ended(End.FAILED, mine.brand, refused.problem);
        }
    }

    /** Asked once: at Polar, a code used twice deletes every token. */
    private Tokens exchange(Asked mine, String code) throws Refused {
        try {
            JSONObject body = new JSONObject().put("state", mine.state).put("code", code).put("proof", mine.proof);
            Homelab.Reply reply = relay(mine.brand.code + "/token", body);
            if (reply.status() != 200) throw new Refused(Problem.UNAVAILABLE);
            return received(mine.brand, reply);
        } catch (Homelab.Refused refused) {
            throw new Refused(ofTheSignIn(refused.problem));
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    private Tokens received(Brand brand, Homelab.Reply reply) throws Refused, Homelab.Refused {
        JSONObject answer = reply.json();
        String access = answer.optString("accessToken");
        String renewal = brand == Brand.WITHINGS ? answer.optString("renewalToken") : null;
        String user = answer.optString("userId");
        long lasts = answer.optLong("expiresIn");
        boolean whole = isToken(access) && (renewal == null || isToken(renewal)) && user.matches("\\d{1,32}") && lasts > 0;
        if (!whole) throw new Refused(Problem.UNAVAILABLE);
        return new Tokens(user, access, renewal, clock.getAsLong() + lasts * 1000, false, false, false);
    }

    private static boolean isToken(String text) {
        return text.matches("[!-~]{1,4096}");
    }

    /** Polar gives nothing to an application before the athlete is registered with it. */
    private int register(Connection mine) throws Refused {
        // A name of our own for them, asked by Polar and used nowhere.
        String body = "{\"member-id\":\"" + Homelab.random() + "\"}";
        Answer answer = call(Brand.POLAR, "POST", "/v3/users", "application/json", body, mine.tokens.access);
        int status = answer.status;
        // 409: they are already, by a former connection or by a request whose answer was lost.
        if (status == 200 || status == 201 || status == 409) update(mine, Tokens::withRegistered);
        return status;
    }

    // Reading.

    /**
     * Asks a brand for the data of the athlete. Withings gives the status of its own in the body.
     *
     * @param path one of READABLE
     */
    Answer ask(Brand brand, String path, Map<String, String> fields) throws Refused {
        if (!isReadable(brand, path, fields)) throw new IllegalArgumentException("Not an address that Chalker reads");
        Connection mine;
        synchronized (this) {
            open();
            mine = connections.get(brand);
        }
        if (mine == null) throw new Refused(Problem.NOT_CONNECTED);
        return brand == Brand.POLAR ? askPolar(mine, path, fields) : askWithings(mine, path, fields);
    }

    private static boolean isReadable(Brand brand, String path, Map<String, String> fields) {
        for (Readable one : READABLE) {
            if (one.brand != brand || !path.matches(one.path)) continue;
            return fields.entrySet().stream().allMatch(field -> one.fields.containsKey(field.getKey()) && field.getValue().matches(one.fields.get(field.getKey())));
        }
        return false;
    }

    /** Its access cannot be renewed: a 401 loses it. It is kept and tried again all the same, in case Polar was wrong. */
    private Answer askPolar(Connection mine, String path, Map<String, String> fields) throws Refused {
        if (!mine.tokens.registered) {
            int status = register(mine);
            if (status == 403) return new Answer(403, ""); // as a reading: the athlete has conditions to accept at Polar
            if (status == 401) throw lost(mine, now -> now.withLost(true));
            if (!mine.tokens.registered) throw new Refused(Problem.UNAVAILABLE);
        }
        String query = fields.isEmpty() ? "" : "?" + Homelab.form(new TreeMap<>(fields));
        Answer answer = call(Brand.POLAR, "GET", path + query, null, null, mine.tokens.access);
        if (answer.status == 401) throw lost(mine, now -> now.withLost(true));
        if (answer.status < 300 && mine.tokens.lost) {
            update(mine, now -> now.withLost(false));
            changed.run();
        }
        return answer;
    }

    private Answer askWithings(Connection mine, String path, Map<String, String> fields) throws Refused {
        Map<String, String> all = new TreeMap<>(fields);
        all.put("action", "getmeas");
        String body = Homelab.form(all);
        String type = "application/x-www-form-urlencoded";
        String token = accessToken(mine, null);
        Answer answer = call(Brand.WITHINGS, "POST", path, type, body, token);
        if (!isRefusedByWithings(answer)) return answer;
        // It ended sooner than it said, or the clock moved: once more, with a new one.
        return call(Brand.WITHINGS, "POST", path, type, body, accessToken(mine, token));
    }

    /** Withings answers 200 whatever happens. 401: « Authentication failed »; 343: « OAuth access token absent or invalid ». */
    private static boolean isRefusedByWithings(Answer answer) {
        if (answer.status == 401) return true;
        if (answer.body.length() > 4096) return false; // data
        try {
            int status = new JSONObject(answer.body).optInt("status");
            return status == 401 || status == 343;
        } catch (JSONException unreadable) {
            return false;
        }
    }

    /**
     * An access that is valid. Two calls at once renew it once: the second one waits, then finds the new one.
     *
     * @param refused the one that Withings has just refused, or null
     */
    private String accessToken(Connection mine, String refused) throws Refused {
        synchronized (mine) {
            if (refused != null && refused.equals(mine.tokens.access)) {
                mine.refused = refused;
                // Kept too: Android may stop the app before the renewal succeeds, and the work that is planned then has to know.
                update(mine, Tokens::withEnded);
            }
            Tokens now = mine.tokens;
            if (now.access == null) throw new Refused(Problem.LOST);
            if (!now.access.equals(mine.refused) && clock.getAsLong() < now.ends - MARGIN) return now.access;
            try {
                return renewed(mine, now);
            } catch (Refused failure) {
                // Withings may have renewed it all the same: the former renewal token then works for 8 hours.
                if (failure.problem == Problem.OFFLINE || failure.problem == Problem.UNAVAILABLE) later.run();
                throw failure;
            }
        }
    }

    /** The lock of `mine` is held. Until the new tokens are kept, `former` stays on the phone and nothing uses them. */
    private String renewed(Connection mine, Tokens former) throws Refused {
        try {
            JSONObject body = new JSONObject().put("renewalToken", former.renewal);
            Homelab.Reply reply;
            try {
                reply = relay("withings/renewal", body);
            } catch (Homelab.Refused refused) {
                if (refused.answered) throw refused;
                reply = relay("withings/renewal", body);
            }
            if (reply.status() == 422) throw lost(mine, Tokens::withoutAny);
            if (reply.status() != 200) throw new Refused(Problem.UNAVAILABLE);
            Tokens next = received(Brand.WITHINGS, reply);
            // The first use of the new access ends the former tokens.
            if (!update(mine, now -> next)) throw new Refused(Problem.UNAVAILABLE);
            if (former.paused) changed.run();
            return next.access;
        } catch (Homelab.Refused refused) {
            if (refused.problem == Homelab.Problem.OFFLINE || refused.problem == Homelab.Problem.UNAVAILABLE) throw new Refused(ofTheSignIn(refused.problem));
            if (!former.paused) {
                update(mine, Tokens::withPaused);
                changed.run();
            }
            throw new Refused(Problem.PAUSED);
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    /**
     * Renews the access of Withings if it has ended, without reading anything.
     *
     * @return whether to try again later
     */
    boolean renewIfDue() {
        Connection mine;
        synchronized (this) {
            open();
            mine = connections.get(Brand.WITHINGS);
        }
        if (mine == null) return false;
        try {
            accessToken(mine, null);
            return false;
        } catch (Refused refused) {
            return refused.problem == Problem.OFFLINE || refused.problem == Problem.UNAVAILABLE;
        }
    }

    // Disconnecting.

    /**
     * Forgets the access at once, with or without a network. Fails, and nothing changes, when the phone cannot.
     *
     * @return what withdraws it at the brand, when that can be; it waits for the network
     */
    Supplier<Withdrawal> disconnect(Brand brand) {
        Connection former;
        synchronized (this) {
            open();
            // First: what stays on the phone would be used again at the next opening.
            if (!kept.get(brand).write(null)) throw new IllegalStateException("The access is still kept");
            former = connections.remove(brand);
            if (asked != null && asked.brand == brand) {
                asked = null;
                keepAsked();
            }
            if (exchanged != null && exchanged.brand == brand) exchanged = null;
        }
        changed.run();
        return () -> {
            if (brand == Brand.WITHINGS) return Withdrawal.BY_HAND;
            if (former == null) return Withdrawal.FAILED;
            try {
                int status = call(Brand.POLAR, "DELETE", "/v3/users/" + former.tokens.user, null, null, former.tokens.access).status;
                return status >= 200 && status < 300 ? Withdrawal.DONE : Withdrawal.FAILED;
            } catch (Refused refused) {
                return refused.problem == Problem.OFFLINE ? Withdrawal.OFFLINE : Withdrawal.FAILED;
            }
        };
    }

    // The network.

    private Homelab.Reply relay(String path, JSONObject json) throws Homelab.Refused {
        byte[] bytes = json.toString().getBytes(StandardCharsets.UTF_8);
        Homelab.Body body = new Homelab.Body() {
            @Override
            public long size() {
                return bytes.length;
            }

            @Override
            public void writeTo(OutputStream to) throws IOException {
                to.write(bytes);
            }
        };
        HttpURLConnection connection = null;
        try {
            connection = homelab.send("POST", "/api/v1/apps/" + path, Map.of("Content-Type", "application/json"), body);
            return Homelab.read(connection, RELAY_LONGEST);
        } catch (IOException cut) {
            throw Homelab.Refused.unanswered(cut);
        } finally {
            if (connection != null) connection.disconnect();
        }
    }

    /** The token goes to the server of its brand alone, and follows no redirect (Homelab.connect). */
    private Answer call(Brand brand, String method, String path, String type, String body, String token) throws Refused {
        HttpURLConnection connection = null;
        try {
            connection = Homelab.connect(servers.get(brand) + path);
            connection.setRequestMethod(method);
            connection.setRequestProperty("Authorization", "Bearer " + token);
            connection.setRequestProperty("Accept", "application/json");
            if (body != null) {
                byte[] bytes = body.getBytes(StandardCharsets.UTF_8);
                connection.setRequestProperty("Content-Type", type);
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(bytes.length);
                try (OutputStream to = connection.getOutputStream()) {
                    to.write(bytes);
                }
            }
            Homelab.Reply reply = Homelab.read(connection, LONGEST);
            return new Answer(reply.status(), reply.text());
        } catch (IOException failure) {
            throw new Refused(ofTheSignIn(Homelab.problemOf(failure)));
        } finally {
            if (connection != null) connection.disconnect();
        }
    }

    private static Problem ofTheSignIn(Homelab.Problem problem) {
        return switch (problem) {
            case OFFLINE -> Problem.OFFLINE;
            case SIGNED_OUT -> Problem.SIGNED_OUT;
            case NOT_MEMBER -> Problem.NOT_MEMBER;
            case UNKNOWN_ATHLETE -> Problem.UNKNOWN_ATHLETE;
            case UNAVAILABLE -> Problem.UNAVAILABLE;
        };
    }

    // What is kept.

    private Refused lost(Connection mine, UnaryOperator<Tokens> left) {
        update(mine, left);
        changed.run();
        return new Refused(Problem.LOST);
    }

    /** False when it was not kept, and nothing changed: the phone could not, or the brand was disconnected meanwhile. */
    private synchronized boolean update(Connection mine, UnaryOperator<Tokens> change) {
        Tokens next = change.apply(mine.tokens);
        if (connections.get(mine.brand) != mine || !kept.get(mine.brand).replace(written(next))) return false;
        mine.tokens = next;
        return true;
    }

    private synchronized void open() {
        if (opened) return;
        opened = true;
        for (Brand brand : Brand.values()) {
            try {
                String text = kept.get(brand).read();
                if (text != null) connections.put(brand, new Connection(brand, read(new JSONObject(text))));
            } catch (JSONException unreadable) {
                // as if it had not been connected
            }
        }
        try {
            String text = keptAsked.read();
            if (text == null) return;
            JSONObject its = new JSONObject(text);
            asked = new Asked(Brand.of(its.getString("brand")), its.getString("state"), its.getString("proof"));
        } catch (JSONException | IllegalArgumentException unreadable) {
            // as if no page was open
        }
    }

    private static Tokens read(JSONObject its) throws JSONException {
        boolean lost = its.getBoolean("lost");
        String access = its.optString("access", null);
        if (access == null && !lost) throw new JSONException("No access");
        return new Tokens(
            its.getString("user"),
            access,
            its.optString("renewal", null),
            its.getLong("ends"),
            its.getBoolean("registered"),
            its.getBoolean("paused"),
            lost
        );
    }

    private static String written(Tokens tokens) {
        try {
            return new JSONObject()
                .put("user", tokens.user)
                .putOpt("access", tokens.access)
                .putOpt("renewal", tokens.renewal)
                .put("ends", tokens.ends)
                .put("registered", tokens.registered)
                .put("paused", tokens.paused)
                .put("lost", tokens.lost)
                .toString();
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    private void keepAsked() {
        try {
            keptAsked.write(
                asked == null ? null : new JSONObject().put("brand", asked.brand.code).put("state", asked.state).put("proof", asked.proof).toString()
            );
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }
}
