package eu.hoareaumarion.chalker;

import android.system.ErrnoException;
import android.system.OsConstants;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLDecoder;
import java.net.URLEncoder;
import java.net.UnknownHostException;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.Base64;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.function.LongSupplier;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * Signing in with Keycloak and calling Chalker as the athlete: the authorization code flow with PKCE of OAuth, for an
 * application without a secret (RFC 8252, ADR 0068). It needs no screen, and nothing here is ever written to the log.
 * The access token is only in memory; what opens a new one is in {@link Kept}. Every call may wait for the network.
 */
final class Homelab {

    static final String CLIENT = "chalker-app";

    /** Why something could not be done. The names are those of src/account/phone.ts. */
    enum Problem {
        OFFLINE("offline"),
        SIGNED_OUT("signed-out"),
        NOT_MEMBER("not-member"),
        UNKNOWN_ATHLETE("unknown-athlete"),
        UNAVAILABLE("unavailable");

        final String code;

        Problem(String code) {
            this.code = code;
        }
    }

    static final class Refused extends Exception {

        final Problem problem;
        /** False when no answer came: the server may have done what it was asked. */
        final boolean answered;

        Refused(Problem problem) {
            this(problem, true);
        }

        private Refused(Problem problem, boolean answered) {
            super(problem.code);
            this.problem = problem;
            this.answered = answered;
        }

        static Refused unanswered(IOException failure) {
            return new Refused(problemOf(failure), false);
        }
    }

    /** Where a text is kept from one opening of the app to the next, unreadable to anything else. */
    interface Kept {
        /** Null when there is none, or when it can no longer be read. */
        String read();

        /**
         * Null forgets it. Never throws: what could not be kept is asked again at the next opening.
         *
         * @return false when it was not kept, or not forgotten
         */
        boolean write(String text);
    }

    /** What a request sends. It is written again when the first token was no longer taken. */
    interface Body {
        /** In bytes, exactly. */
        long size();

        void writeTo(OutputStream to) throws IOException;
    }

    /** How a sign-in ended. */
    enum End {
        SIGNED_IN,
        /** The athlete, or the sign-in page, gave up. */
        LEFT,
        /** The account `name` is not in the group. */
        REFUSED,
        /** The address answers no sign-in that is under way: another application may have sent it. */
        NOT_OURS,
    }

    record Ended(End end, String name) {}

    /** A sign-in page that is open. It is kept, since Android may stop the app meanwhile. */
    private record Asked(String state, String nonce, String verifier) {}

    /** An account that is signed in. Its own lock is held while a token is renewed. */
    private static final class Session {

        final String name;
        final String id;
        String refreshToken;
        String accessToken;
        long accessEnds;

        Session(String name, String id, String refreshToken) {
            this.name = name;
            this.id = id;
            this.refreshToken = refreshToken;
        }
    }

    private static final int CONNECT = 15_000;
    private static final int READ = 30_000;
    /** An access token is renewed this long before its end, in milliseconds. */
    private static final long MARGIN = 30_000;
    private static final int LONGEST = 1 << 20;

    /** Nothing of a body leaves for this long: the network is gone. The server gives up after the same time. */
    long longestStall = 30_000;

    private final String issuer;
    private final String site;
    private final String returnAddress;
    private final Kept kept;
    private final LongSupplier elapsed;
    private volatile Runnable changed = () -> {};

    private boolean opened;
    private Session session;
    private Asked asked;
    private JSONObject endpoints;

    /**
     * @param elapsed milliseconds that only go forward. The clock of the phone may be wrong, so nothing here reads it.
     */
    Homelab(String issuer, String site, String returnAddress, Kept kept, LongSupplier elapsed) {
        this.issuer = issuer;
        this.site = site;
        this.returnAddress = returnAddress;
        this.kept = kept;
        this.elapsed = elapsed;
    }

    /** Calls `changed` when somebody is signed in or out. */
    void tell(Runnable changed) {
        this.changed = changed;
    }

    /** The address of the account that is signed in, or null. */
    synchronized String name() {
        open();
        return session == null ? null : session.name;
    }

    /** The address of the sign-in page. Asking for it also tells whether there is a network. */
    String begin(boolean another) throws Refused {
        String page = endpoint("authorization_endpoint");
        Asked now = new Asked(random(), random(), random());
        synchronized (this) {
            open();
            asked = now;
            keep();
        }
        Map<String, String> query = new HashMap<>();
        query.put("client_id", CLIENT);
        query.put("response_type", "code");
        query.put("redirect_uri", returnAddress);
        query.put("scope", "openid email offline_access");
        query.put("state", now.state);
        query.put("nonce", now.nonce);
        query.put("code_challenge", base64(sha256(now.verifier)));
        query.put("code_challenge_method", "S256");
        if (another) query.put("prompt", "login"); // even when the browser remembers somebody
        return page + (page.contains("?") ? "&" : "?") + form(query);
    }

    /** The sign-in page was closed: what it could still send back is refused. */
    synchronized void giveUp() {
        open();
        asked = null;
        keep();
    }

    /** What the sign-in page sent back, to the return address. */
    Ended finish(String address) throws Refused {
        Map<String, String> answer = answerIn(returnAddress, address);
        Asked mine;
        synchronized (this) {
            open();
            mine = asked;
            if (answer == null || mine == null || !same(mine.state, answer.get("state"))) return new Ended(End.NOT_OURS, null);
            String from = answer.get("iss"); // RFC 9207
            if (from != null && !from.equals(issuer)) return new Ended(End.NOT_OURS, null);
            asked = null; // once
            keep();
        }
        String error = answer.get("error");
        if ("access_denied".equals(error)) return new Ended(End.LEFT, null);
        String code = answer.get("code");
        if (error != null || code == null) throw new Refused(Problem.UNAVAILABLE);

        Reply reply = post(
            endpoint("token_endpoint"),
            Map.of(
                "grant_type",
                "authorization_code",
                "client_id",
                CLIENT,
                "code",
                code,
                "redirect_uri",
                returnAddress,
                "code_verifier",
                mine.verifier
            )
        );
        if (reply.status != 200) throw new Refused(Problem.UNAVAILABLE);
        Session found = signedIn(reply.json(), mine.nonce);

        // Whether the account is in the group is for Chalker to say. When it does not answer, the next call tells.
        try {
            HttpURLConnection me = connect(site + "/api/v1/me");
            try {
                if (exchange(me, found.accessToken, null) == 403 && refusal(me) == Problem.NOT_MEMBER) {
                    end(found.refreshToken);
                    return new Ended(End.REFUSED, found.name);
                }
            } finally {
                me.disconnect();
            }
        } catch (IOException unanswered) {
            // signed in all the same
        }

        Session former;
        synchronized (this) {
            former = session;
            session = found;
            keep();
        }
        changed.run();
        // The same person again may be in the same session at Keycloak, which must then stay.
        if (former != null && (found.id.isEmpty() || !former.id.equals(found.id))) end(former.refreshToken);
        return new Ended(End.SIGNED_IN, found.name);
    }

    /**
     * Forgets the account at once, with or without a network. Fails, and nothing changes, when the phone cannot.
     *
     * @return what tells Keycloak, when it can be reached; to run apart
     */
    Runnable signOut() {
        Session former;
        synchronized (this) {
            open();
            // First: what stays on the phone would be signed in again at the next opening.
            if (!kept.write(null)) throw new IllegalStateException("The account is still kept");
            former = session;
            session = null;
            asked = null;
        }
        changed.run();
        return () -> {
            if (former != null) end(former.refreshToken);
        };
    }

    /** {@link #send} without a body, to read. */
    HttpURLConnection get(String path) throws Refused {
        try {
            return send("GET", path, Map.of(), null);
        } catch (IOException impossible) {
            throw new IllegalStateException(impossible); // there is no body
        }
    }

    /**
     * Calls an address of Chalker as the athlete. The answer is open, with any status that is not a {@link Problem}: the
     * caller disconnects it. An answer that comes before the end of the body, such as 413, is given like any other.
     *
     * @param body null for none
     * @throws IOException what {@link Body#writeTo} itself threw, and nothing else
     */
    HttpURLConnection send(String method, String path, Map<String, String> headers, Body body) throws Refused, IOException {
        // The token goes to Chalker alone: a path cannot name another server, nor leave the addresses of the app.
        if (!path.matches("/api/v1/[A-Za-z0-9/_-]+(\\?[A-Za-z0-9=&%._~-]*)?")) throw new IllegalArgumentException("Not an address of Chalker");
        Session mine;
        synchronized (this) {
            open();
            mine = session;
        }
        if (mine == null) throw new Refused(Problem.SIGNED_OUT);
        String refusedToken = null;
        while (true) {
            String token = accessToken(mine, refusedToken);
            HttpURLConnection answer = null;
            Refused refused;
            try {
                answer = connect(site + path);
                answer.setRequestMethod(method);
                headers.forEach(answer::setRequestProperty);
                int status = exchange(answer, token, body);
                if (status == 401 && refusedToken == null) {
                    // It ended sooner than it said, or Keycloak changed its keys: once more, with a new one.
                    answer.disconnect();
                    refusedToken = token;
                    continue;
                }
                if (status == 403) refused = new Refused(refusal(answer));
                // 401 with a new token: Chalker does not accept what Keycloak gives. Signing in again would not help.
                else if (status == 401 || status >= 500 || (status >= 300 && status < 400)) refused = new Refused(Problem.UNAVAILABLE);
                else return answer;
            } catch (Unwritten given) {
                answer.disconnect();
                throw given.reason;
            } catch (Stalled nothingLeft) {
                refused = new Refused(Problem.OFFLINE, false);
            } catch (IOException failure) {
                refused = Refused.unanswered(failure);
            }
            if (answer != null) answer.disconnect();
            throw refused;
        }
    }

    /** The body could not be given: what its writeTo threw. */
    private static final class Unwritten extends IOException {

        final IOException reason;

        Unwritten(IOException reason) {
            this.reason = reason;
        }
    }

    /** Nothing of the body has left for too long. */
    private static final class Stalled extends IOException {}

    /** The status of the answer. */
    private int exchange(HttpURLConnection connection, String accessToken, Body body) throws IOException {
        connection.setRequestProperty("Authorization", "Bearer " + accessToken);
        if (body == null) return connection.getResponseCode();
        connection.setDoOutput(true);
        connection.setFixedLengthStreamingMode(body.size());
        Leaving leaving = new Leaving(connection, connection.getOutputStream(), longestStall);
        try {
            body.writeTo(leaving);
            leaving.close();
        } catch (IOException failure) {
            leaving.end();
            if (leaving.stalled) throw new Stalled();
            if (!leaving.cut) throw new Unwritten(failure);
            // A server that refuses a body may close before its end: what it answered says more.
            try {
                return connection.getResponseCode();
            } catch (IOException none) {
                throw failure;
            }
        } finally {
            leaving.end();
        }
        return connection.getResponseCode();
    }

    /**
     * A body on its way. Java has no time limit for writing: a thread of its own closes the connection when nothing has
     * left for too long, and ends with it.
     */
    private static final class Leaving extends OutputStream {

        private static final int PIECE = 16 * 1024;

        private final HttpURLConnection connection;
        private final OutputStream to;
        private final long limit;
        private final Thread watch = new Thread(this::watch, "chalker-body");
        private long left = System.nanoTime();
        private boolean ended;

        /** The connection failed, not the body. */
        volatile boolean cut;
        volatile boolean stalled;

        /** @param limit in milliseconds */
        Leaving(HttpURLConnection connection, OutputStream to, long limit) {
            this.connection = connection;
            this.to = to;
            this.limit = limit * 1_000_000;
            watch.start();
        }

        private void watch() {
            synchronized (this) {
                while (!ended) {
                    long rest = limit - (System.nanoTime() - left);
                    if (rest <= 0) {
                        stalled = true;
                        break;
                    }
                    try {
                        wait(rest / 1_000_000 + 1);
                    } catch (InterruptedException nobodyDoes) {
                        return;
                    }
                }
            }
            if (stalled) connection.disconnect();
        }

        @Override
        public void write(int one) throws IOException {
            write(new byte[] { (byte) one }, 0, 1);
        }

        @Override
        public void write(byte[] bytes, int from, int size) throws IOException {
            for (int at = from; at < from + size; at += PIECE) {
                int piece = at;
                leave(() -> to.write(bytes, piece, Math.min(PIECE, from + size - piece)));
            }
        }

        @Override
        public void flush() throws IOException {
            leave(to::flush);
        }

        @Override
        public void close() throws IOException {
            leave(to::close);
        }

        private interface Step {
            void run() throws IOException;
        }

        private void leave(Step step) throws IOException {
            try {
                step.run();
            } catch (IOException failure) {
                cut = true;
                throw failure;
            }
            synchronized (this) {
                left = System.nanoTime();
            }
        }

        void end() {
            synchronized (this) {
                ended = true;
                notifyAll();
            }
            boolean interrupted = false;
            while (true) {
                try {
                    watch.join();
                    break;
                } catch (InterruptedException later) {
                    interrupted = true;
                }
            }
            if (interrupted) Thread.currentThread().interrupt();
        }
    }

    /** A token that is valid. Two calls at once renew it once: the second one waits, then finds the new one. */
    private String accessToken(Session mine, String refusedToken) throws Refused {
        synchronized (mine) {
            boolean usable = mine.accessToken != null && !mine.accessToken.equals(refusedToken);
            if (usable && elapsed.getAsLong() < mine.accessEnds) return mine.accessToken;
            mine.accessToken = null;
            Reply reply = post(
                endpoint("token_endpoint"),
                Map.of("grant_type", "refresh_token", "client_id", CLIENT, "refresh_token", mine.refreshToken)
            );
            JSONObject tokens = reply.status == 200 || reply.status == 400 ? reply.json() : new JSONObject();
            if (reply.status == 400 && "invalid_grant".equals(tokens.optString("error"))) {
                boolean mineEnded;
                synchronized (this) {
                    mineEnded = session == mine;
                    if (mineEnded) {
                        session = null;
                        keep();
                    }
                }
                if (mineEnded) changed.run();
                throw new Refused(Problem.SIGNED_OUT);
            }
            if (reply.status != 200) throw new Refused(Problem.UNAVAILABLE);
            String refreshed = tokens.optString("refresh_token");
            boolean gone;
            synchronized (this) {
                gone = session != mine;
                hold(mine, tokens);
                if (!refreshed.isEmpty()) mine.refreshToken = refreshed;
                if (!gone) keep();
            }
            if (gone) {
                // Signed out meanwhile.
                end(mine.refreshToken);
                throw new Refused(Problem.SIGNED_OUT);
            }
            return mine.accessToken;
        }
    }

    private void hold(Session of, JSONObject tokens) throws Refused {
        String token = tokens.optString("access_token");
        if (token.isEmpty()) throw new Refused(Problem.UNAVAILABLE);
        of.accessToken = token;
        long lasts = tokens.optLong("expires_in", 60) * 1000;
        of.accessEnds = elapsed.getAsLong() + Math.max(lasts - MARGIN, lasts / 2);
    }

    /**
     * Who signed in, by the ID token. It comes straight from Keycloak over TLS, which stands for its signature (OpenID
     * Connect Core 3.1.3.7, 6). Its dates are not compared with the clock of the phone: the nonce, made for this sign-in
     * and used once, already says that it is not an old one.
     */
    private Session signedIn(JSONObject tokens, String nonce) throws Refused {
        try {
            String[] parts = tokens.getString("id_token").split("\\.");
            JSONObject claims = new JSONObject(new String(Base64.getUrlDecoder().decode(parts[1]), StandardCharsets.UTF_8));
            Object audience = claims.get("aud");
            boolean forUs = audience instanceof JSONArray several ? holds(several) : CLIENT.equals(audience);
            if (!forUs || !CLIENT.equals(claims.optString("azp", CLIENT))) throw new Refused(Problem.UNAVAILABLE);
            if (!issuer.equals(claims.getString("iss")) || !same(nonce, claims.optString("nonce"))) throw new Refused(Problem.UNAVAILABLE);
            String name = claims.optString("email");
            if (name.isEmpty()) name = claims.optString("preferred_username");
            if (name.isEmpty()) name = claims.getString("sub");
            Session found = new Session(name, claims.optString("sid"), tokens.getString("refresh_token"));
            hold(found, tokens);
            return found;
        } catch (JSONException | IllegalArgumentException | ArrayIndexOutOfBoundsException unreadable) {
            throw new Refused(Problem.UNAVAILABLE);
        }
    }

    private static boolean holds(JSONArray audiences) {
        for (int at = 0; at < audiences.length(); at++) if (CLIENT.equals(audiences.opt(at))) return true;
        return false;
    }

    /** Ends a session at Keycloak, with every token it gave; nothing when it cannot be reached. */
    private void end(String refreshToken) {
        try {
            post(endpoint("end_session_endpoint"), Map.of("client_id", CLIENT, "refresh_token", refreshToken));
        } catch (Refused unreachable) {
            // it ends by itself, after 30 days without use
        }
    }

    private synchronized void open() {
        if (opened) return;
        opened = true;
        String text = kept.read();
        if (text == null) return;
        try {
            JSONObject all = new JSONObject(text);
            if (all.optJSONObject("session") instanceof JSONObject its) {
                session = new Session(its.getString("name"), its.getString("id"), its.getString("refreshToken"));
            }
            if (all.optJSONObject("asked") instanceof JSONObject its) {
                asked = new Asked(its.getString("state"), its.getString("nonce"), its.getString("verifier"));
            }
        } catch (JSONException unreadable) {
            // as if nobody had signed in
        }
    }

    private synchronized void keep() {
        try {
            JSONObject all = new JSONObject();
            if (session != null) {
                all.put("session", new JSONObject().put("name", session.name).put("id", session.id).put("refreshToken", session.refreshToken));
            }
            if (asked != null) {
                all.put("asked", new JSONObject().put("state", asked.state).put("nonce", asked.nonce).put("verifier", asked.verifier));
            }
            kept.write(all.length() == 0 ? null : all.toString());
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    /** The addresses of Keycloak, as it publishes them, read once. */
    private String endpoint(String name) throws Refused {
        JSONObject known;
        synchronized (this) {
            known = endpoints;
        }
        // The sign-in page is opened by the browser: only asking again tells whether there is a network.
        if (known == null || name.equals("authorization_endpoint")) {
            try {
                HttpURLConnection connection = connect(issuer + "/.well-known/openid-configuration");
                try {
                    Reply reply = read(connection);
                    if (reply.status != 200) throw new Refused(Problem.UNAVAILABLE);
                    known = reply.json();
                } finally {
                    connection.disconnect();
                }
            } catch (IOException failure) {
                throw Refused.unanswered(failure);
            }
            if (!issuer.equals(known.optString("issuer"))) throw new Refused(Problem.UNAVAILABLE);
            synchronized (this) {
                endpoints = known;
            }
        }
        String address = known.optString(name);
        if (address.isEmpty()) throw new Refused(Problem.UNAVAILABLE);
        return address;
    }

    record Reply(int status, String text) {
        JSONObject json() throws Refused {
            try {
                return new JSONObject(text);
            } catch (JSONException unreadable) {
                throw new Refused(Problem.UNAVAILABLE);
            }
        }
    }

    private Reply post(String address, Map<String, String> fields) throws Refused {
        try {
            HttpURLConnection connection = connect(address);
            try {
                byte[] body = form(fields).getBytes(StandardCharsets.US_ASCII);
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(body.length);
                connection.setRequestProperty("Content-Type", "application/x-www-form-urlencoded");
                try (var to = connection.getOutputStream()) {
                    to.write(body);
                }
                return read(connection);
            } finally {
                connection.disconnect();
            }
        } catch (IOException failure) {
            throw Refused.unanswered(failure);
        }
    }

    static HttpURLConnection connect(String address) throws IOException {
        HttpURLConnection connection = (HttpURLConnection) new URL(address).openConnection();
        connection.setConnectTimeout(CONNECT);
        connection.setReadTimeout(READ);
        connection.setUseCaches(false);
        connection.setInstanceFollowRedirects(false); // a token would follow to another server
        return connection;
    }

    private static Reply read(HttpURLConnection connection) throws IOException {
        return read(connection, LONGEST);
    }

    /** @param longest in bytes: more is refused */
    static Reply read(HttpURLConnection connection, int longest) throws IOException {
        int status = connection.getResponseCode();
        InputStream body = status < 400 ? connection.getInputStream() : connection.getErrorStream();
        if (body == null) return new Reply(status, "");
        ByteArrayOutputStream text = new ByteArrayOutputStream();
        byte[] some = new byte[8192];
        for (int size; (size = body.read(some)) != -1; ) {
            text.write(some, 0, size);
            if (text.size() > longest) throw new IOException("The answer is too long");
        }
        return new Reply(status, new String(text.toByteArray(), StandardCharsets.UTF_8));
    }

    /** Why Chalker answered 403. */
    private static Problem refusal(HttpURLConnection answer) throws IOException {
        try {
            return switch (read(answer).json().optString("error")) {
                case "not_a_member" -> Problem.NOT_MEMBER;
                case "unknown_athlete" -> Problem.UNKNOWN_ATHLETE;
                default -> Problem.UNAVAILABLE;
            };
        } catch (Refused unreadable) {
            return unreadable.problem;
        }
    }

    /**
     * No network, or a server that does not answer. Android tells the first without a permission: a name that is not
     * found, or no way to the server.
     */
    static Problem problemOf(IOException failure) {
        for (Throwable cause = failure; cause != null; cause = cause.getCause()) {
            if (cause instanceof UnknownHostException) return Problem.OFFLINE;
            if (cause instanceof ErrnoException system) {
                List<Integer> cut = Arrays.asList(OsConstants.ENETUNREACH, OsConstants.ENETDOWN, OsConstants.EHOSTUNREACH, OsConstants.ECONNABORTED);
                if (cut.contains(system.errno)) return Problem.OFFLINE;
            }
        }
        return Problem.UNAVAILABLE;
    }

    /** What an address of return holds, or null when it is not one. */
    static Map<String, String> answerIn(String returnAddress, String address) {
        if (address == null || !address.startsWith(returnAddress + "?")) return null;
        String query = address.substring(returnAddress.length() + 1).split("#", 2)[0];
        Map<String, String> all = new HashMap<>();
        for (String one : query.split("&")) {
            String[] pair = one.split("=", 2);
            try {
                String name = decoded(pair[0]);
                if (all.put(name, pair.length == 2 ? decoded(pair[1]) : "") != null) return null; // twice: not who was asked
            } catch (IllegalArgumentException malformed) {
                return null;
            }
        }
        return all;
    }

    static String form(Map<String, String> fields) {
        StringBuilder text = new StringBuilder();
        fields.forEach((name, value) -> text.append(text.length() == 0 ? "" : "&").append(encoded(name)).append('=').append(encoded(value)));
        return text.toString();
    }

    // With the name of the charset: the others need Android 13.
    private static String encoded(String text) {
        try {
            return URLEncoder.encode(text, "UTF-8");
        } catch (IOException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    private static String decoded(String text) {
        try {
            return URLDecoder.decode(text, "UTF-8");
        } catch (IOException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    static String random() {
        byte[] bytes = new byte[32];
        new SecureRandom().nextBytes(bytes);
        return base64(bytes);
    }

    static String base64(byte[] bytes) {
        return Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
    }

    static byte[] sha256(String text) {
        try {
            return MessageDigest.getInstance("SHA-256").digest(text.getBytes(StandardCharsets.US_ASCII));
        } catch (GeneralSecurityException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    static boolean same(String mine, String theirs) {
        return theirs != null && MessageDigest.isEqual(mine.getBytes(StandardCharsets.UTF_8), theirs.getBytes(StandardCharsets.UTF_8));
    }
}
