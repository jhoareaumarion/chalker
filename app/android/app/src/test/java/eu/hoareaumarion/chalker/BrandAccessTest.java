package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import eu.hoareaumarion.chalker.BrandAccess.Brand;
import eu.hoareaumarion.chalker.BrandAccess.End;
import eu.hoareaumarion.chalker.BrandAccess.Ended;
import eu.hoareaumarion.chalker.BrandAccess.Problem;
import eu.hoareaumarion.chalker.BrandAccess.State;
import eu.hoareaumarion.chalker.BrandAccess.Withdrawal;
import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.Base64;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.function.Supplier;
import org.json.JSONException;
import org.json.JSONObject;
import org.junit.After;
import org.junit.Before;
import org.junit.Test;

/** The connections to Polar and Withings, against a small server that stands for Keycloak, the relay and both brands. */
public class BrandAccessTest {

    private static final String APP = "eu.hoareaumarion.chalker";
    private static final String RETURN = APP + ":/connected";
    private static final Map<String, String> WEIGHT = Map.of("meastypes", "1,6");
    private static final long HOUR = 3_600_000;

    /** What is kept on the phone. */
    private static final class Memory implements BrandAccess.Kept {

        volatile String text;
        /** There is no room left, or the Keystore does not answer. */
        volatile boolean full;
        /** The phone can no longer remove what it keeps. */
        volatile boolean stuck;

        @Override
        public String read() {
            return text;
        }

        @Override
        public boolean write(String text) {
            if (stuck && text == null) return false;
            this.text = full ? null : text;
            return !full;
        }

        @Override
        public boolean replace(String text) {
            if (!full) this.text = text;
            return !full;
        }
    }

    private record Request(String method, String path, String token, String body) {
        JSONObject json() throws JSONException {
            return new JSONObject(body);
        }
    }

    private record Answer(int status, String body, String location) {
        Answer(int status, String body) {
            this(status, body, null);
        }
    }

    /** Null as an answer: the request was read, and done, but the connection is cut before anything comes back. */
    private final class Server implements AutoCloseable {

        final ServerSocket socket = new ServerSocket(0, 50, InetAddress.getLoopbackAddress());
        final List<Request> requests = Collections.synchronizedList(new ArrayList<>());
        final Map<String, Callable<Answer>> answers = Collections.synchronizedMap(new HashMap<>());
        final String address = "http://localhost:" + socket.getLocalPort();
        /** Of Withings: the renewals made, and the oldest one whose tokens still work. */
        int renewals;
        int oldest;

        Server() throws IOException {
            Thread accepting = new Thread(() -> {
                while (!socket.isClosed()) {
                    try {
                        Socket one = socket.accept();
                        new Thread(() -> serve(one)).start();
                    } catch (IOException closed) {
                        return;
                    }
                }
            });
            accepting.setDaemon(true);
            accepting.start();
        }

        private void serve(Socket one) {
            try (one) {
                BufferedReader from = new BufferedReader(new InputStreamReader(one.getInputStream(), StandardCharsets.US_ASCII));
                String[] first = from.readLine().split(" ");
                int length = 0;
                String token = null;
                for (String line; !(line = from.readLine()).isEmpty(); ) {
                    String[] header = line.split(": ", 2);
                    if (header[0].equalsIgnoreCase("Content-Length")) length = Integer.parseInt(header[1]);
                    if (header[0].equalsIgnoreCase("Authorization")) token = header[1];
                }
                char[] body = new char[length];
                for (int at = 0; at < length; ) at += from.read(body, at, length - at);
                Request request = new Request(first[0], first[1], token, new String(body));
                requests.add(request);
                Callable<Answer> given = answers.get(first[1].split("\\?")[0]);
                Answer answer = given != null ? given.call() : usual(request);
                if (answer == null) return;
                byte[] bytes = answer.body.getBytes(StandardCharsets.UTF_8);
                String head = "HTTP/1.1 " + answer.status + " x\r\nConnection: close\r\n";
                if (answer.location != null) head += "Location: " + answer.location + "\r\n";
                if (answer.status != 204) head += "Content-Length: " + bytes.length + "\r\n";
                one.getOutputStream().write((head + "\r\n").getBytes(StandardCharsets.US_ASCII));
                one.getOutputStream().write(bytes);
                one.getOutputStream().flush();
            } catch (Exception gone) {
                // the client closed it
            }
        }

        private Answer usual(Request request) throws JSONException {
            String path = request.path.split("\\?")[0];
            return switch (path) {
                case "/realm/.well-known/openid-configuration" -> new Answer(
                    200,
                    new JSONObject().put("issuer", address + "/realm").put("token_endpoint", address + "/token").toString()
                );
                case "/token" -> new Answer(200, "{\"access_token\":\"chalker-access\",\"expires_in\":300}");
                case "/api/v1/apps/polar/sign-in", "/api/v1/apps/withings/sign-in" -> new Answer(
                    200,
                    new JSONObject().put("consentUrl", "http://brand.test/consent?a=1").put("state", "state-" + requests.size()).toString()
                );
                case "/api/v1/apps/polar/token" -> new Answer(
                    200,
                    "{\"accessToken\":\"polar-access\",\"expiresIn\":31535999,\"userId\":\"4242\",\"later\":1}"
                );
                case "/api/v1/apps/withings/token" -> withings();
                case "/api/v1/apps/withings/renewal" -> renew(request.json().getString("renewalToken"));
                case "/polar/v3/users" -> new Answer(200, "{}");
                case "/polar/v3/users/4242" -> new Answer(204, "");
                case "/polar/v3/exercises" -> new Answer(200, "[]");
                case "/withings/measure" -> measure(request.token);
                default -> new Answer(404, "");
            };
        }

        /** As Withings says: the former tokens work until the new access is used. */
        synchronized Answer renew(String token) throws JSONException {
            int number = Integer.parseInt(token.substring("renewal-".length()));
            if (number < oldest) return new Answer(422, "{\"error\":\"refused\"}");
            renewals++;
            return withings();
        }

        private Answer withings() throws JSONException {
            return new Answer(
                200,
                new JSONObject()
                    .put("accessToken", "access-" + renewals)
                    .put("expiresIn", 10800)
                    .put("userId", "77")
                    .put("scope", "user.metrics")
                    .put("renewalToken", "renewal-" + renewals)
                    .toString()
            );
        }

        private synchronized Answer measure(String token) {
            int number = Integer.parseInt(token.substring("Bearer access-".length()));
            if (number < oldest) return new Answer(200, "{\"status\":401}");
            oldest = number;
            return new Answer(200, "{\"status\":0,\"body\":{\"measuregrps\":[]}}");
        }

        List<Request> to(String path) {
            synchronized (requests) {
                return requests.stream().filter(one -> one.path.split("\\?")[0].equals(path)).toList();
            }
        }

        @Override
        public void close() throws IOException {
            socket.close();
        }
    }

    private static final String RENEWAL = "/api/v1/apps/withings/renewal";
    private static final String MEASURE = "/withings/measure";

    private Server server;
    private final Memory account = new Memory();
    private final Map<Brand, Memory> kept = Map.of(Brand.POLAR, new Memory(), Brand.WITHINGS, new Memory());
    private final Memory connecting = new Memory();
    private volatile long now = 1_000_000;
    private final AtomicInteger later = new AtomicInteger();
    private Homelab homelab;
    private BrandAccess access;

    @Before
    public void start() throws IOException {
        server = new Server();
        signIn();
        open();
    }

    @After
    public void stop() throws IOException {
        server.close();
    }

    private void signIn() {
        account.text = "{\"session\":{\"name\":\"athlete@exemple.fr\",\"id\":\"1\",\"refreshToken\":\"chalker-refresh\"}}";
    }

    /** As after the app is opened again: only what is kept remains. */
    private void open() {
        open(Map.of(Brand.POLAR, server.address + "/polar", Brand.WITHINGS, server.address + "/withings"));
    }

    private void open(Map<Brand, String> servers) {
        homelab = new Homelab(server.address + "/realm", server.address, APP + ":/signin", account, () -> 0);
        access = new BrandAccess(homelab, servers, server.address, APP, Map.copyOf(kept), connecting, () -> now, later::incrementAndGet);
    }

    /** The state that the relay gave. */
    private String begin(Brand brand) throws Exception {
        assertEquals("http://brand.test/consent?a=1", access.begin(brand));
        return new JSONObject(connecting.text).getString("state");
    }

    private void connect(Brand brand) throws Exception {
        assertEquals(new Ended(End.CONNECTED, brand, null), access.finish(RETURN + "?state=" + begin(brand) + "&code=sealed"));
    }

    private BrandAccess.Answer weigh() throws BrandAccess.Refused {
        return access.ask(Brand.WITHINGS, "/measure", WEIGHT);
    }

    private static Problem problemOf(Callable<?> work) {
        return assertThrows(BrandAccess.Refused.class, work::call).problem;
    }

    private String keptRenewal() throws JSONException {
        return new JSONObject(kept.get(Brand.WITHINGS).text).getString("renewal");
    }

    // Connecting.

    @Test
    public void connectsWithAProofThatOnlyThePhoneKnew() throws Exception {
        String state = begin(Brand.WITHINGS);
        Request asked = server.to("/api/v1/apps/withings/sign-in").get(0);
        assertEquals("Bearer chalker-access", asked.token);
        assertEquals(State.NONE, access.state(Brand.WITHINGS));

        assertEquals(End.CONNECTED, access.finish(RETURN + "?state=" + state + "&code=sealed%2Bcode").end());

        JSONObject exchange = server.to("/api/v1/apps/withings/token").get(0).json();
        assertEquals("sealed+code", exchange.getString("code"));
        assertEquals(state, exchange.getString("state"));
        byte[] hash = MessageDigest.getInstance("SHA-256").digest(exchange.getString("proof").getBytes(StandardCharsets.US_ASCII));
        assertEquals(asked.json().getString("proofHash"), Base64.getUrlEncoder().withoutPadding().encodeToString(hash));
        assertFalse(asked.body.contains(exchange.getString("proof")));
        assertTrue(exchange.getString("proof").matches("[A-Za-z0-9_-]{43}"));
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
        assertEquals(State.NONE, access.state(Brand.POLAR));
        assertNull(connecting.text);
        assertEquals("{\"status\":0,\"body\":{\"measuregrps\":[]}}", weigh().body());
    }

    @Test
    public void aReturnThatWasNotAskedForChangesNothing() throws Exception {
        assertEquals(End.NOT_OURS, access.finish(RETURN + "?state=s&code=c").end());
        String state = begin(Brand.POLAR);
        for (String address : new String[] {
            null,
            "",
            RETURN,
            RETURN + "?code=c",
            RETURN + "?state=&code=c",
            RETURN + "?state=another&code=c",
            RETURN + "?state=another&error=denied",
            RETURN + "?state=another&code=c&state=" + state,
            RETURN + "?state=" + state + "&code=%zz",
            RETURN + "/more?state=" + state + "&code=c",
            APP + ":/signin?state=" + state + "&code=c",
            "https://elsewhere.test/connected?state=" + state + "&code=c",
        }) {
            assertEquals(address, End.NOT_OURS, access.finish(address).end());
        }
        assertEquals(0, server.to("/api/v1/apps/polar/token").size());
        assertEquals(Brand.POLAR, access.asked());
        // The real one still ends it, once.
        assertEquals(End.CONNECTED, access.finish(RETURN + "?state=" + state + "&code=c").end());
        assertEquals(End.NOT_OURS, access.finish(RETURN + "?state=" + state + "&code=c").end());
        assertEquals(1, server.to("/api/v1/apps/polar/token").size());
    }

    @Test
    public void theReturnOfTheSignInToChalkerAndThatOfABrandAreToldApart() throws Exception {
        for (String mine : new String[] { RETURN, RETURN + "?state=s&code=c", RETURN + "#x" }) assertTrue(mine, BrandAccess.isReturn(APP, mine));
        for (String other : new String[] { null, "", APP + ":/signin?state=s&code=c", APP + ":/signin?next=" + RETURN, RETURN + "s?state=s", APP + ".test:/connected?state=s" }) {
            assertFalse(other, BrandAccess.isReturn(APP, other));
        }
        String state = begin(Brand.POLAR);
        assertEquals(Homelab.End.NOT_OURS, homelab.finish(RETURN + "?state=" + state + "&code=c").end());
        assertEquals(End.CONNECTED, access.finish(RETURN + "?state=" + state + "&code=c").end());
    }

    @Test
    public void onlyTheLastSignInCanEnd() throws Exception {
        String polar = begin(Brand.POLAR);
        String proof = connecting.text;
        String withings = begin(Brand.WITHINGS);
        assertNotEquals(proof, connecting.text);
        assertEquals(End.NOT_OURS, access.finish(RETURN + "?state=" + polar + "&code=c").end());
        assertEquals(new Ended(End.CONNECTED, Brand.WITHINGS, null), access.finish(RETURN + "?state=" + withings + "&code=c"));
    }

    @Test
    public void theSignInEndsInAnAppThatAndroidStoppedMeanwhile() throws Exception {
        String state = begin(Brand.WITHINGS);
        open();
        assertEquals(Brand.WITHINGS, access.asked());
        assertEquals(End.CONNECTED, access.finish(RETURN + "?state=" + state + "&code=c").end());
        open();
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
        assertNull(access.asked());
        assertEquals(200, weigh().status());
    }

    @Test
    public void aPageThatWasLeftOrRefusedChangesNothing() throws Exception {
        connect(Brand.WITHINGS);
        String before = kept.get(Brand.WITHINGS).text;
        String left = begin(Brand.WITHINGS);
        access.giveUp();
        assertEquals(End.NOT_OURS, access.finish(RETURN + "?state=" + left + "&code=c").end());
        assertEquals(new Ended(End.DENIED, Brand.WITHINGS, null), access.finish(RETURN + "?state=" + begin(Brand.WITHINGS) + "&error=denied"));
        Ended failed = new Ended(End.FAILED, Brand.WITHINGS, Problem.UNAVAILABLE);
        assertEquals(failed, access.finish(RETURN + "?state=" + begin(Brand.WITHINGS) + "&error=failed"));
        assertEquals(failed, access.finish(RETURN + "?state=" + begin(Brand.WITHINGS)));
        assertEquals(before, kept.get(Brand.WITHINGS).text);
        assertEquals(1, server.to("/api/v1/apps/withings/token").size());
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
    }

    @Test
    public void saysWhyItCannotConnect() throws Exception {
        String path = "/api/v1/apps/polar/sign-in";
        for (int status : new int[] { 400, 404, 429, 503 }) {
            server.answers.put(path, () -> new Answer(status, "{\"error\":\"x\"}"));
            assertEquals(Problem.UNAVAILABLE, problemOf(() -> access.begin(Brand.POLAR)));
        }
        server.answers.put(path, () -> new Answer(403, "{\"error\":\"not_a_member\"}"));
        assertEquals(Problem.NOT_MEMBER, problemOf(() -> access.begin(Brand.POLAR)));
        server.answers.put(path, () -> new Answer(403, "{\"error\":\"unknown_athlete\"}"));
        assertEquals(Problem.UNKNOWN_ATHLETE, problemOf(() -> access.begin(Brand.POLAR)));
        // Not a page of the web: another application would open.
        for (String page : new String[] { "", "intent://x#Intent;end", "eu.hoareaumarion.chalker:/connected?state=s", "javascript:1" }) {
            server.answers.put(path, () -> new Answer(200, new JSONObject().put("consentUrl", page).put("state", "s").toString()));
            assertEquals(page, Problem.UNAVAILABLE, problemOf(() -> access.begin(Brand.POLAR)));
        }
        assertNull(connecting.text);
        account.text = null;
        open();
        assertEquals(Problem.SIGNED_OUT, problemOf(() -> access.begin(Brand.POLAR)));
    }

    @Test
    public void asksForTheTokensOnceWhateverTheAnswer() throws Exception {
        String path = "/api/v1/apps/polar/token";
        List<Answer> answers = new ArrayList<>();
        for (int status : new int[] { 400, 404, 410, 422, 429, 503 }) answers.add(new Answer(status, "{\"error\":\"x\"}"));
        for (String body : new String[] {
            "",
            "{}",
            "{\"accessToken\":\"a b\",\"expiresIn\":1,\"userId\":\"1\"}",
            "{\"accessToken\":\"a\",\"expiresIn\":1,\"userId\":\"../1\"}",
            "{\"accessToken\":\"a\",\"userId\":\"1\"}",
        }) {
            answers.add(new Answer(200, body));
        }
        answers.add(null); // lost
        for (Answer answer : answers) {
            server.answers.put(path, () -> answer);
            server.requests.clear();
            String state = begin(Brand.POLAR);
            assertEquals(new Ended(End.FAILED, Brand.POLAR, Problem.UNAVAILABLE), access.finish(RETURN + "?state=" + state + "&code=c"));
            assertEquals(1, server.to(path).size());
            assertEquals(State.NONE, access.state(Brand.POLAR));
            assertNull(kept.get(Brand.POLAR).text);
        }
        server.answers.put(path, () -> new Answer(403, "{\"error\":\"not_a_member\"}"));
        assertEquals(Problem.NOT_MEMBER, access.finish(RETURN + "?state=" + begin(Brand.POLAR) + "&code=c").problem());
    }

    @Test
    public void isNotConnectedWhenThePhoneKeepsNothing() throws Exception {
        kept.get(Brand.WITHINGS).full = true;
        assertEquals(new Ended(End.FAILED, Brand.WITHINGS, Problem.UNAVAILABLE), access.finish(RETURN + "?state=" + begin(Brand.WITHINGS) + "&code=c"));
        assertEquals(State.NONE, access.state(Brand.WITHINGS));
    }

    // The renewal of Withings.

    private void connectedForALongTime() throws Exception {
        connect(Brand.WITHINGS);
        weigh();
        now += 4 * HOUR;
        server.requests.clear();
    }

    @Test
    public void renewsBeforeTheEndAndKeepsTheNewTokensFirst() throws Exception {
        connect(Brand.WITHINGS);
        now += 2 * HOUR;
        weigh();
        assertEquals(0, server.to(RENEWAL).size());

        now += HOUR;
        String[] keptAtFirstUse = { null };
        server.answers.put(MEASURE, () -> {
            keptAtFirstUse[0] = keptRenewal();
            return new Answer(200, "{\"status\":0}");
        });
        weigh();
        assertEquals("renewal-0", server.to(RENEWAL).get(0).json().getString("renewalToken"));
        assertEquals("Bearer access-1", server.to(MEASURE).get(1).token);
        assertEquals("renewal-1", keptAtFirstUse[0]);
        assertEquals(0, later.get());
    }

    @Test
    public void asksAgainAtOnceWithTheFormerTokenWhenTheAnswerIsLost() throws Exception {
        connectedForALongTime();
        server.answers.put(RENEWAL, () -> {
            server.answers.remove(RENEWAL);
            server.renew("renewal-0");
            return null;
        });
        assertEquals("{\"status\":0,\"body\":{\"measuregrps\":[]}}", weigh().body());
        assertEquals(2, server.to(RENEWAL).size());
        for (Request one : server.to(RENEWAL)) assertEquals("renewal-0", one.json().getString("renewalToken"));
        assertEquals("renewal-2", keptRenewal());
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
    }

    @Test
    public void keepsTheFormerTokenAsLongAsNoAnswerComes() throws Exception {
        connectedForALongTime();
        server.answers.put(RENEWAL, () -> {
            server.renew("renewal-0");
            return null;
        });
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertEquals(2, server.to(RENEWAL).size());
        assertEquals(0, server.to(MEASURE).size());
        assertEquals("renewal-0", keptRenewal());
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
        assertEquals(1, later.get());

        // Android stops the app, then the work that was planned runs: still without an answer, then with one.
        open();
        assertTrue(access.renewIfDue());
        server.answers.remove(RENEWAL);
        assertFalse(access.renewIfDue());
        assertNotEquals("renewal-0", keptRenewal());
        assertEquals(0, new JSONObject(weigh().body()).getInt("status"));
    }

    @Test
    public void doesNotUseTokensThatThePhoneCouldNotKeep() throws Exception {
        connectedForALongTime();
        kept.get(Brand.WITHINGS).full = true;
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertEquals(0, server.to(MEASURE).size());
        assertEquals("renewal-0", keptRenewal());
        assertEquals(1, later.get());

        kept.get(Brand.WITHINGS).full = false;
        open();
        assertEquals(0, new JSONObject(weigh().body()).getInt("status"));
        assertEquals("renewal-2", keptRenewal());
    }

    @Test
    public void goesOnWithTheNewTokensWhenTheAppStopsBeforeTheirFirstUse() throws Exception {
        connectedForALongTime();
        assertFalse(access.renewIfDue());
        open();
        weigh();
        assertEquals(1, server.to(RENEWAL).size());
        assertEquals("Bearer access-1", server.to(MEASURE).get(0).token);
    }

    @Test
    public void twoReadingsAtOnceRenewOnce() throws Exception {
        connectedForALongTime();
        CountDownLatch both = new CountDownLatch(2);
        server.answers.put(RENEWAL, () -> {
            Thread.sleep(300);
            return server.renew("renewal-0");
        });
        ExecutorService threads = Executors.newFixedThreadPool(3);
        try {
            Callable<BrandAccess.Answer> reading = () -> {
                both.countDown();
                both.await();
                return weigh();
            };
            Future<BrandAccess.Answer> one = threads.submit(reading);
            Future<BrandAccess.Answer> other = threads.submit(reading);
            Future<Boolean> work = threads.submit(() -> {
                both.await();
                return access.renewIfDue();
            });
            assertEquals(0, new JSONObject(one.get().body()).getInt("status"));
            assertEquals(0, new JSONObject(other.get().body()).getInt("status"));
            assertFalse(work.get());
        } finally {
            threads.shutdown();
        }
        assertEquals(1, server.to(RENEWAL).size());
        assertEquals("renewal-1", keptRenewal());
    }

    @Test
    public void renewsAnAccessThatWithingsNoLongerTakesOnceOnly() throws Exception {
        connect(Brand.WITHINGS);
        for (Answer refusal : new Answer[] { new Answer(200, "{\"status\":401}"), new Answer(200, "{\"status\":343}"), new Answer(401, "") }) {
            server.requests.clear();
            server.answers.put(MEASURE, () -> refusal);
            assertEquals(refusal.status, weigh().status()); // given as it is, and nothing is lost
            assertEquals(1, server.to(RENEWAL).size());
            assertEquals(2, server.to(MEASURE).size());
            assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
        }
        // Another refusal is not about the access.
        server.requests.clear();
        server.answers.put(MEASURE, () -> new Answer(200, "{\"status\":601}"));
        assertEquals("{\"status\":601}", weigh().body());
        assertEquals(0, server.to(RENEWAL).size());
    }

    @Test
    public void aRefusedAccessIsNotUsedAgainWhileItsRenewalFails() throws Exception {
        connect(Brand.WITHINGS);
        server.answers.put(MEASURE, () -> new Answer(200, "{\"status\":401}"));
        server.answers.put(RENEWAL, () -> new Answer(503, ""));
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertTrue(access.renewIfDue());
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertEquals(1, server.to(MEASURE).size());
    }

    @Test
    public void aRefusedAccessIsRenewedByThePlannedWorkOfAnAppThatAndroidStopped() throws Exception {
        connect(Brand.WITHINGS);
        server.answers.put(MEASURE, () -> new Answer(200, "{\"status\":401}"));
        server.answers.put(RENEWAL, () -> new Answer(503, ""));
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertEquals(1, later.get());

        open();
        server.answers.clear();
        server.requests.clear();
        assertFalse(access.renewIfDue());
        assertEquals(1, server.to(RENEWAL).size());
        assertEquals(0, new JSONObject(weigh().body()).getInt("status"));
        assertEquals(1, server.to(RENEWAL).size());
    }

    @Test
    public void onlyA422LosesTheConnection() throws Exception {
        connectedForALongTime();
        for (Answer answer : new Answer[] {
            new Answer(400, ""),
            new Answer(404, ""),
            new Answer(410, ""),
            new Answer(413, ""),
            new Answer(429, ""),
            new Answer(500, ""),
            new Answer(503, "{\"error\":\"brand_unavailable\"}"),
            new Answer(302, "", "http://elsewhere.test/"),
            new Answer(200, ""),
            new Answer(200, "{\"accessToken\":\"a\",\"expiresIn\":1,\"userId\":\"1\"}"),
            // 401 with a new token too: Chalker takes nothing that Keycloak gives, and signing in again would not help.
            new Answer(401, ""),
        }) {
            server.answers.put(RENEWAL, () -> answer);
            int before = later.get();
            server.requests.clear();
            assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
            // Only an answer that is lost is asked for again at once. After a 401, Homelab does it with a new token.
            assertEquals(answer.status == 401 ? 2 : 1, server.to(RENEWAL).size());
            assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
            assertEquals("renewal-0", keptRenewal());
            assertEquals(before + 1, later.get());
        }
        server.answers.put(RENEWAL, () -> new Answer(422, "{\"error\":\"refused\"}"));
        int before = later.get();
        assertEquals(Problem.LOST, problemOf(this::weigh));
        assertEquals(before, later.get());
        assertFalse(kept.get(Brand.WITHINGS).text.contains("renewal-0"));

        open();
        assertEquals(State.LOST, access.state(Brand.WITHINGS));
        server.requests.clear();
        assertEquals(Problem.LOST, problemOf(this::weigh));
        assertFalse(access.renewIfDue());
        assertEquals(List.of(), server.requests);
        server.answers.clear();
        connect(Brand.WITHINGS);
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
    }

    @Test
    public void isPausedWhileTheSignInToChalkerIsWhatFails() throws Exception {
        connectedForALongTime();
        for (String reason : new String[] { "not_a_member", "unknown_athlete" }) {
            server.answers.put(RENEWAL, () -> new Answer(403, "{\"error\":\"" + reason + "\"}"));
            assertEquals(Problem.PAUSED, problemOf(this::weigh));
            assertEquals(State.PAUSED, access.state(Brand.WITHINGS));
        }
        server.answers.clear();
        account.text = null;
        open();
        assertEquals(State.PAUSED, access.state(Brand.WITHINGS));
        assertEquals(Problem.PAUSED, problemOf(this::weigh));
        assertFalse(access.renewIfDue());
        assertEquals("renewal-0", keptRenewal());
        assertEquals(0, later.get());

        signIn();
        open();
        assertEquals(200, weigh().status());
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS));
    }

    @Test
    public void theAccessGoesOnWithoutTheSignInToChalkerUntilItsEnd() throws Exception {
        connect(Brand.WITHINGS);
        connect(Brand.POLAR);
        account.text = null;
        open();
        assertEquals(200, weigh().status());
        now += 1000 * HOUR;
        assertEquals(Problem.PAUSED, problemOf(this::weigh));
        assertEquals(200, access.ask(Brand.POLAR, "/v3/exercises", Map.of()).status());
        assertEquals(State.CONNECTED, access.state(Brand.POLAR));
    }

    // Reading.

    @Test
    public void readsOnlyWhatIsNeeded() throws Exception {
        connect(Brand.POLAR);
        connect(Brand.WITHINGS);
        server.requests.clear();
        access.ask(Brand.POLAR, "/v3/exercises", Map.of("samples", "true", "zones", "true"));
        access.ask(Brand.POLAR, "/v3/exercises/2AC312F", Map.of());
        access.ask(Brand.POLAR, "/v3/users/sleep", Map.of());
        access.ask(Brand.POLAR, "/v3/users/nightly-recharge/2026-12-24", Map.of());
        access.ask(Brand.WITHINGS, "/measure", Map.of("meastypes", "1,6,8,76", "category", "1", "lastupdate", "1766000000", "offset", "3"));
        assertEquals(
            List.of("/polar/v3/exercises?samples=true&zones=true", "/polar/v3/exercises/2AC312F", "/polar/v3/users/sleep", "/polar/v3/users/nightly-recharge/2026-12-24", MEASURE),
            server.requests.stream().map(Request::path).toList()
        );
        assertEquals("action=getmeas&category=1&lastupdate=1766000000&meastypes=1%2C6%2C8%2C76&offset=3", server.requests.get(4).body);
        assertTrue(server.requests.subList(0, 4).stream().allMatch(one -> one.token.equals("Bearer polar-access") && one.method.equals("GET")));

        server.requests.clear();
        for (String path : new String[] {
            "",
            "/v3/users",
            "/v3/users/4242",
            "/v3/exercises/../users/4242",
            "/v3/exercises?route=true",
            "/v3/exercises/1/gpx",
            "/v3/users/sleep/today",
            "@elsewhere.test/v3/exercises",
            "https://elsewhere.test/v3/exercises",
            "/measure",
        }) {
            assertThrows(path, IllegalArgumentException.class, () -> access.ask(Brand.POLAR, path, Map.of()));
        }
        assertThrows(IllegalArgumentException.class, () -> access.ask(Brand.POLAR, "/v3/exercises", Map.of("route", "true")));
        assertThrows(IllegalArgumentException.class, () -> access.ask(Brand.WITHINGS, "/measure", Map.of("action", "getactivity")));
        assertThrows(IllegalArgumentException.class, () -> access.ask(Brand.WITHINGS, "/measure", Map.of("meastypes", "1&action=x")));
        assertThrows(IllegalArgumentException.class, () -> access.ask(Brand.WITHINGS, "/v2/user", Map.of()));
        assertEquals(List.of(), server.requests);
    }

    @Test
    public void givesTheOtherAnswersAsTheyAreAndFollowsNoRedirect() throws Exception {
        assertEquals(Problem.NOT_CONNECTED, problemOf(() -> access.ask(Brand.POLAR, "/v3/exercises", Map.of())));
        connect(Brand.POLAR);
        for (int status : new int[] { 204, 403, 404, 429, 500 }) {
            server.answers.put("/polar/v3/exercises", () -> new Answer(status, status == 204 ? "" : "no"));
            assertEquals(new BrandAccess.Answer(status, status == 204 ? "" : "no"), access.ask(Brand.POLAR, "/v3/exercises", Map.of()));
        }
        server.answers.put("/polar/v3/exercises", () -> new Answer(302, "", server.address + "/elsewhere"));
        assertEquals(302, access.ask(Brand.POLAR, "/v3/exercises", Map.of()).status());
        assertEquals(0, server.to("/elsewhere").size());
        assertEquals(State.CONNECTED, access.state(Brand.POLAR));
    }

    @Test
    public void registersTheAthleteAtPolarBeforeReading() throws Exception {
        server.answers.put("/polar/v3/users", () -> null);
        connect(Brand.POLAR); // the answer was lost: connected all the same
        assertEquals("Bearer polar-access", server.to("/polar/v3/users").get(0).token);
        assertEquals(Problem.UNAVAILABLE, problemOf(() -> access.ask(Brand.POLAR, "/v3/exercises", Map.of())));
        server.answers.put("/polar/v3/users", () -> new Answer(403, "why"));
        assertEquals(new BrandAccess.Answer(403, ""), access.ask(Brand.POLAR, "/v3/exercises", Map.of()));
        assertEquals(0, server.to("/polar/v3/exercises").size());

        server.answers.put("/polar/v3/users", () -> new Answer(409, "")); // they were, since the lost answer
        assertEquals(200, access.ask(Brand.POLAR, "/v3/exercises", Map.of()).status());
        int asked = server.to("/polar/v3/users").size();
        open();
        assertEquals(200, access.ask(Brand.POLAR, "/v3/exercises", Map.of()).status());
        assertEquals(asked, server.to("/polar/v3/users").size());
    }

    @Test
    public void a401OfPolarLosesTheConnectionUntilItTakesTheAccessAgain() throws Exception {
        connect(Brand.POLAR);
        server.answers.put("/polar/v3/exercises", () -> new Answer(401, ""));
        assertEquals(Problem.LOST, problemOf(() -> access.ask(Brand.POLAR, "/v3/exercises", Map.of())));
        open();
        assertEquals(State.LOST, access.state(Brand.POLAR));
        server.answers.clear();
        assertEquals(200, access.ask(Brand.POLAR, "/v3/exercises", Map.of()).status());
        assertEquals(State.CONNECTED, access.state(Brand.POLAR));
    }

    @Test
    public void noTokenIsInAResultOrAnError() throws Exception {
        List<String> given = new ArrayList<>();
        given.add(access.finish(RETURN + "?state=" + begin(Brand.WITHINGS) + "&code=sealed").toString());
        given.add(weigh().toString());
        now += 4 * HOUR;
        for (Answer answer : new Answer[] {
            null,
            new Answer(503, "renewal-9"),
            new Answer(200, "access-9 renewal-9"),
            new Answer(200, "{\"accessToken\":\"access-9\\n\",\"renewalToken\":\"renewal-9\",\"expiresIn\":1,\"userId\":\"1\"}"),
            new Answer(422, "renewal-9"),
        }) {
            server.answers.put(RENEWAL, () -> answer);
            for (Throwable one = assertThrows(BrandAccess.Refused.class, this::weigh); one != null; one = one.getCause()) given.add(one.toString());
        }
        for (String one : given) assertFalse(one, one.matches("(?s).*(access|renewal|refresh)-.*"));
    }

    // Disconnecting.

    @Test
    public void forgetsFirstThenWithdrawsAtPolar() throws Exception {
        connect(Brand.POLAR);
        Supplier<Withdrawal> telling = access.disconnect(Brand.POLAR);
        assertEquals(State.NONE, access.state(Brand.POLAR));
        assertNull(kept.get(Brand.POLAR).text);
        assertEquals(0, server.to("/polar/v3/users/4242").size());
        assertEquals(Withdrawal.DONE, telling.get());
        Request told = server.to("/polar/v3/users/4242").get(0);
        assertEquals(List.of("DELETE", "Bearer polar-access"), List.of(told.method, told.token));

        connect(Brand.POLAR);
        server.answers.put("/polar/v3/users/4242", () -> new Answer(500, ""));
        assertEquals(Withdrawal.FAILED, access.disconnect(Brand.POLAR).get());
        assertEquals(Withdrawal.FAILED, access.disconnect(Brand.POLAR).get()); // there is none any more
        assertEquals(State.NONE, access.state(Brand.POLAR));
    }

    @Test
    public void disconnectsWithoutANetworkAndLeavesWithingsToTheAthlete() throws Exception {
        connect(Brand.POLAR);
        connect(Brand.WITHINGS);
        open(Map.of(Brand.POLAR, "http://polar.invalid", Brand.WITHINGS, "http://withings.invalid"));
        assertEquals(Withdrawal.OFFLINE, access.disconnect(Brand.POLAR).get());
        assertEquals(State.NONE, access.state(Brand.POLAR));
        assertEquals(State.CONNECTED, access.state(Brand.WITHINGS)); // the other one stays
        assertEquals(Withdrawal.BY_HAND, access.disconnect(Brand.WITHINGS).get());
        assertNull(kept.get(Brand.WITHINGS).text);
    }

    @Test
    public void staysConnectedWhenThePhoneCannotForget() throws Exception {
        connect(Brand.POLAR);
        kept.get(Brand.POLAR).stuck = true;
        assertThrows(IllegalStateException.class, () -> access.disconnect(Brand.POLAR));
        assertEquals(State.CONNECTED, access.state(Brand.POLAR));
        assertEquals(0, server.to("/polar/v3/users/4242").size());
    }

    @Test
    public void nothingComesBackAfterADisconnectionDuringARenewalOrASignIn() throws Exception {
        connectedForALongTime();
        server.answers.put(RENEWAL, () -> {
            access.disconnect(Brand.WITHINGS);
            return server.renew("renewal-0");
        });
        assertEquals(Problem.UNAVAILABLE, problemOf(this::weigh));
        assertEquals(0, server.to(MEASURE).size());
        assertNull(kept.get(Brand.WITHINGS).text);
        assertFalse(access.renewIfDue());

        String state = begin(Brand.POLAR);
        server.answers.put("/api/v1/apps/polar/token", () -> {
            access.disconnect(Brand.POLAR);
            return new Answer(200, "{\"accessToken\":\"polar-access\",\"expiresIn\":9,\"userId\":\"4242\"}");
        });
        assertEquals(End.FAILED, access.finish(RETURN + "?state=" + state + "&code=c").end());
        assertNull(kept.get(Brand.POLAR).text);

        String left = begin(Brand.WITHINGS);
        access.disconnect(Brand.WITHINGS);
        assertEquals(End.NOT_OURS, access.finish(RETURN + "?state=" + left + "&code=c").end());
    }

    @Test
    public void whatIsKeptButCannotBeReadIsNoConnection() {
        for (String text : new String[] { "", "not json", "{}", "{\"user\":\"1\",\"ends\":1,\"registered\":true,\"paused\":false,\"lost\":false}" }) {
            kept.get(Brand.POLAR).text = text;
            connecting.text = text;
            open();
            assertEquals(State.NONE, access.state(Brand.POLAR));
            assertNull(access.asked());
        }
    }
}
