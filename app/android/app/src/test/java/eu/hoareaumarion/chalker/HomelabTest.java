package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertSame;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import java.io.BufferedReader;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.ConnectException;
import java.net.InetAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.net.URLDecoder;
import java.net.UnknownHostException;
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
import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.After;
import org.junit.Before;
import org.junit.Test;

/** Signing in and calling Chalker, against a small server that stands for both Keycloak and Chalker. */
public class HomelabTest {

    private static final String RETURN = "eu.hoareaumarion.chalker:/signin";

    /** What is kept on the phone, and a Keystore that can lose its key. */
    private static final class Memory implements Homelab.Kept {

        volatile String text;
        /** The phone can no longer remove what it keeps. */
        volatile boolean stuck;

        @Override
        public String read() {
            return text;
        }

        @Override
        public boolean write(String text) {
            if (stuck && text == null) return false;
            this.text = text;
            return true;
        }
    }

    private record Request(String method, String path, String token, String sha256, String body, Map<String, String> fields) {}

    private record Answer(int status, String body, String location) {
        Answer(int status, String body) {
            this(status, body, null);
        }
    }

    /** Each connection has one request. `answers` replaces what a path answers. */
    private final class Server implements AutoCloseable {

        final ServerSocket socket = new ServerSocket(0, 50, InetAddress.getLoopbackAddress());
        final List<Request> requests = Collections.synchronizedList(new ArrayList<>());
        final Map<String, Callable<Answer>> answers = Collections.synchronizedMap(new HashMap<>());
        final String address = "http://localhost:" + socket.getLocalPort();
        int tokens;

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
                String sha256 = null;
                for (String line; !(line = from.readLine()).isEmpty(); ) {
                    String[] header = line.split(": ", 2);
                    if (header[0].equalsIgnoreCase("Content-Length")) length = Integer.parseInt(header[1]);
                    if (header[0].equalsIgnoreCase("Authorization")) token = header[1];
                    if (header[0].equalsIgnoreCase("X-Sha256")) sha256 = header[1];
                }
                char[] body = new char[length];
                for (int at = 0; at < length; ) at += from.read(body, at, length - at);
                Request request = new Request(first[0], first[1], token, sha256, new String(body), fields(new String(body)));
                requests.add(request);
                Callable<Answer> given = answers.get(first[1]);
                Answer answer = given != null ? given.call() : usual(request);
                OutputStream to = one.getOutputStream();
                byte[] bytes = answer.body.getBytes(StandardCharsets.UTF_8);
                String location = answer.location == null ? "" : "Location: " + answer.location + "\r\n";
                String head = "HTTP/1.1 " + answer.status + " x\r\nConnection: close\r\n" + location + "Content-Length: " + bytes.length + "\r\n\r\n";
                to.write(head.getBytes(StandardCharsets.US_ASCII));
                to.write(bytes);
                to.flush();
            } catch (Exception gone) {
                // the client closed it
            }
        }

        private Answer usual(Request request) throws Exception {
            return switch (request.path) {
                case "/realm/.well-known/openid-configuration" -> new Answer(
                    200,
                    new JSONObject()
                        .put("issuer", address + "/realm")
                        .put("authorization_endpoint", address + "/auth")
                        .put("token_endpoint", address + "/token")
                        .put("end_session_endpoint", address + "/logout")
                        .toString()
                );
                case "/token" -> tokens(claims());
                case "/logout" -> new Answer(204, "");
                case "/api/v1/me" -> new Answer(200, "{}");
                default -> new Answer(404, "{\"error\":\"not_found\"}");
            };
        }

        synchronized Answer tokens(JSONObject claims) throws Exception {
            tokens++;
            String idToken = "e30." + Base64.getUrlEncoder().withoutPadding().encodeToString(claims.toString().getBytes(StandardCharsets.UTF_8)) + ".x";
            return new Answer(
                200,
                new JSONObject()
                    .put("access_token", "access-" + tokens)
                    .put("refresh_token", "refresh-" + tokens)
                    .put("expires_in", 300)
                    .put("id_token", idToken)
                    .toString()
            );
        }

        /** Of an ID token made years ago: the clock of the phone is not read. */
        JSONObject claims() throws Exception {
            return new JSONObject()
                .put("iss", address + "/realm")
                .put("aud", Homelab.CLIENT)
                .put("sub", "1")
                .put("sid", "sid-1")
                .put("exp", 1)
                .put("iat", 1)
                .put("nonce", nonce)
                .put("email", "athlete@exemple.fr");
        }

        long count(String path) {
            return requests.stream().filter(one -> one.path.equals(path)).count();
        }

        Request last(String path) {
            return requests.stream().filter(one -> one.path.equals(path)).reduce((one, next) -> next).orElseThrow();
        }

        @Override
        public void close() throws IOException {
            socket.close();
        }
    }

    private Server server;
    private final Memory memory = new Memory();
    private volatile long now;
    private volatile String nonce;
    private int changes;
    private Homelab homelab;

    @Before
    public void start() throws IOException {
        server = new Server();
        homelab = opened();
    }

    @After
    public void stop() throws IOException {
        server.close();
    }

    /** As after the app is opened again: only what is kept remains. */
    private Homelab opened() {
        Homelab one = new Homelab(server.address + "/realm", server.address, RETURN, memory, () -> now);
        one.tell(() -> changes++);
        return one;
    }

    private static Map<String, String> fields(String query) throws IOException {
        Map<String, String> all = new HashMap<>();
        for (String one : query.split("&")) {
            String[] pair = one.split("=", 2);
            if (pair.length == 2) all.put(pair[0], URLDecoder.decode(pair[1], "UTF-8"));
        }
        return all;
    }

    private Map<String, String> begin(boolean another) throws Exception {
        String page = homelab.begin(another);
        assertTrue(page.startsWith(server.address + "/auth?"));
        Map<String, String> query = fields(page.substring(page.indexOf('?') + 1));
        nonce = query.get("nonce");
        return query;
    }

    private Homelab.Ended signIn() throws Exception {
        return homelab.finish(RETURN + "?code=the-code&state=" + begin(false).get("state"));
    }

    private static Homelab.Problem problemOf(Callable<?> work) {
        return assertThrows(Homelab.Refused.class, work::call).problem;
    }

    private int status(String path) throws Exception {
        return homelab.get(path).getResponseCode();
    }

    @Test
    public void signsInWithACodeAndTheProofThatItAskedForIt() throws Exception {
        Map<String, String> asked = begin(false);
        assertEquals(Homelab.CLIENT, asked.get("client_id"));
        assertEquals("code", asked.get("response_type"));
        assertEquals(RETURN, asked.get("redirect_uri"));
        assertEquals("S256", asked.get("code_challenge_method"));
        assertTrue(asked.get("scope").contains("offline_access"));
        assertNull(asked.get("prompt"));

        Homelab.Ended ended = homelab.finish(RETURN + "?state=" + asked.get("state") + "&iss=" + server.address + "/realm&code=the-code");

        assertEquals(new Homelab.Ended(Homelab.End.SIGNED_IN, "athlete@exemple.fr"), ended);
        assertEquals("athlete@exemple.fr", homelab.name());
        assertEquals(1, changes);
        Map<String, String> exchange = server.last("/token").fields;
        assertEquals("the-code", exchange.get("code"));
        assertEquals(RETURN, exchange.get("redirect_uri"));
        assertNull(exchange.get("client_secret"));
        byte[] proof = MessageDigest.getInstance("SHA-256").digest(exchange.get("code_verifier").getBytes(StandardCharsets.US_ASCII));
        assertEquals(asked.get("code_challenge"), Base64.getUrlEncoder().withoutPadding().encodeToString(proof));
        assertEquals("Bearer access-1", server.last("/api/v1/me").token);
        assertFalse(memory.text.contains("access-1"));
    }

    @Test
    public void eachSignInHasItsOwnStateNonceAndProof() throws Exception {
        Map<String, String> one = begin(false);
        Map<String, String> other = begin(false);
        for (String name : List.of("state", "nonce", "code_challenge")) assertNotEquals(one.get(name), other.get(name));
        // Only the last one can end.
        assertEquals(Homelab.End.NOT_OURS, homelab.finish(RETURN + "?code=c&state=" + one.get("state")).end());
        assertEquals(Homelab.End.SIGNED_IN, homelab.finish(RETURN + "?code=c&state=" + other.get("state")).end());
    }

    @Test
    public void anotherAccountAsksForThePasswordAgain() throws Exception {
        assertEquals("login", begin(true).get("prompt"));
    }

    @Test
    public void anAddressThatAnswersNoSignInChangesNothing() throws Exception {
        assertEquals(Homelab.End.NOT_OURS, homelab.finish(RETURN + "?code=c&state=s").end());
        String state = begin(false).get("state");
        for (String address : new String[] {
            null,
            "",
            RETURN,
            RETURN + "?code=c",
            RETURN + "?code=c&state=",
            RETURN + "?code=c&state=wrong",
            RETURN + "?code=c&state=wrong&state=" + state,
            RETURN + "?code=c&state=" + state + "&iss=https://elsewhere.test",
            RETURN + "?code=%zz&state=" + state,
            RETURN + "/other?code=c&state=" + state,
            "https://elsewhere.test/signin?code=c&state=" + state,
        }) {
            assertEquals(address, Homelab.End.NOT_OURS, homelab.finish(address).end());
        }
        assertEquals(0, server.count("/token"));
        // The real one still ends it, once.
        assertEquals(Homelab.End.SIGNED_IN, homelab.finish(RETURN + "?code=c&state=" + state).end());
        assertEquals(Homelab.End.NOT_OURS, homelab.finish(RETURN + "?code=c&state=" + state).end());
    }

    @Test
    public void anIdTokenMadeForSomethingElseIsRefused() throws Exception {
        Map<String, Object> wrong = Map.of(
            "nonce",
            "another",
            "iss",
            "https://elsewhere.test",
            "aud",
            new JSONArray(List.of("chalker")),
            "azp",
            "chalker"
        );
        for (Map.Entry<String, Object> claim : wrong.entrySet()) {
            server.answers.put("/token", () -> server.tokens(server.claims().put(claim.getKey(), claim.getValue())));
            assertEquals(claim.getKey(), Homelab.Problem.UNAVAILABLE, problemOf(this::signIn));
            assertNull(homelab.name());
        }
        server.answers.put("/token", () -> new Answer(200, "{\"access_token\":\"a\",\"refresh_token\":\"r\",\"id_token\":\"not one\"}"));
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(this::signIn));
        server.answers.put("/token", () -> server.tokens(server.claims().put("aud", new JSONArray(List.of("other", Homelab.CLIENT)))));
        assertEquals(Homelab.End.SIGNED_IN, signIn().end());
    }

    @Test
    public void leavingTheSignInPageChangesNothing() throws Exception {
        String state = begin(false).get("state");
        homelab.giveUp();
        assertEquals(Homelab.End.NOT_OURS, homelab.finish(RETURN + "?code=c&state=" + state).end());
        assertNull(memory.text);

        assertEquals(Homelab.End.LEFT, homelab.finish(RETURN + "?error=access_denied&state=" + begin(false).get("state")).end());
        String later = begin(false).get("state");
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.finish(RETURN + "?error=server_error&state=" + later)));
        assertNull(homelab.name());
    }

    @Test
    public void theSignInEndsInAnAppThatAndroidStoppedMeanwhile() throws Exception {
        String state = begin(false).get("state");
        homelab = opened();
        assertEquals(Homelab.End.SIGNED_IN, homelab.finish(RETURN + "?code=c&state=" + state).end());
        homelab = opened();
        assertEquals("athlete@exemple.fr", homelab.name());
        assertEquals(200, status("/api/v1/me"));
        assertEquals("refresh-1", server.last("/token").fields.get("refresh_token"));
    }

    @Test
    public void anAccountOutsideTheGroupIsNotSignedIn() throws Exception {
        signIn();
        server.answers.put("/api/v1/me", () -> new Answer(403, "{\"error\":\"not_a_member\"}"));
        server.answers.put("/token", () -> server.tokens(server.claims().put("email", "autre@exemple.fr").put("sid", "sid-2")));
        assertEquals(new Homelab.Ended(Homelab.End.REFUSED, "autre@exemple.fr"), signIn());
        assertEquals("refresh-2", server.last("/logout").fields.get("refresh_token"));
        assertEquals("athlete@exemple.fr", homelab.name()); // nothing changed
        assertEquals(1, server.count("/logout"));
    }

    @Test
    public void anAccountWithoutALogbookOrASiteThatDoesNotAnswerDoesNotStopTheSignIn() throws Exception {
        server.answers.put("/api/v1/me", () -> new Answer(403, "{\"error\":\"unknown_athlete\"}"));
        assertEquals(Homelab.End.SIGNED_IN, signIn().end());
        assertEquals(Homelab.Problem.UNKNOWN_ATHLETE, problemOf(() -> homelab.get("/api/v1/me")));
        server.answers.put("/api/v1/me", () -> new Answer(503, ""));
        assertEquals(Homelab.End.SIGNED_IN, signIn().end());
        server.answers.put("/api/v1/me", () -> new Answer(403, "<html>"));
        assertEquals(Homelab.End.SIGNED_IN, signIn().end());
    }

    @Test
    public void anotherAccountTakesThePlaceOfTheFormer() throws Exception {
        signIn();
        signIn(); // in the same session at Keycloak, which must stay
        assertEquals(0, server.count("/logout"));
        server.answers.put("/token", () -> server.tokens(server.claims().put("email", "b@exemple.fr").put("sid", "sid-2")));
        signIn();
        assertEquals("b@exemple.fr", homelab.name());
        assertEquals("refresh-2", server.last("/logout").fields.get("refresh_token"));
    }

    @Test
    public void aTokenIsRenewedBeforeItsEndByATimeThatOnlyGoesForward() throws Exception {
        signIn();
        now += 269_000;
        assertEquals(200, status("/api/v1/me"));
        assertEquals("Bearer access-1", server.last("/api/v1/me").token);
        now += 2_000;
        assertEquals(200, status("/api/v1/me"));
        assertEquals("Bearer access-2", server.last("/api/v1/me").token);
        assertTrue(memory.text.contains("refresh-2")); // the former may work only once
        assertFalse(memory.text.contains("refresh-1"));
    }

    @Test
    public void twoCallsAtOnceRenewTheTokenOnce() throws Exception {
        signIn();
        now += 300_000;
        CountDownLatch together = new CountDownLatch(8);
        ExecutorService threads = Executors.newFixedThreadPool(8);
        List<Future<Integer>> calls = new ArrayList<>();
        for (int call = 0; call < 8; call++) {
            calls.add(threads.submit(() -> {
                together.countDown();
                together.await();
                return status("/api/v1/me");
            }));
        }
        for (Future<Integer> call : calls) assertEquals(200, (int) call.get());
        threads.shutdown();
        assertEquals(2, server.count("/token"));
    }

    @Test
    public void aTokenThatChalkerNoLongerTakesIsRenewedOnce() throws Exception {
        signIn();
        server.answers.put("/api/v1/export", () ->
            "Bearer access-1".equals(server.last("/api/v1/export").token) ? new Answer(401, "{}") : new Answer(200, "{}"));
        assertEquals(200, status("/api/v1/export"));
        assertEquals(2, server.count("/api/v1/export"));

        // Never taken: signing in again would not help, and nobody is signed out.
        server.answers.put("/api/v1/export", () -> new Answer(401, "{}"));
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.get("/api/v1/export")));
        assertEquals(4, server.count("/api/v1/export"));
        assertEquals("athlete@exemple.fr", homelab.name());
    }

    @Test
    public void aSignInThatHasEndedIsForgotten() throws Exception {
        signIn();
        now += 300_000;
        server.answers.put("/token", () -> new Answer(400, "{\"error\":\"invalid_grant\"}"));
        assertEquals(Homelab.Problem.SIGNED_OUT, problemOf(() -> homelab.get("/api/v1/me")));
        assertNull(homelab.name());
        assertNull(memory.text);
        assertEquals(2, changes);
        assertEquals(Homelab.Problem.SIGNED_OUT, problemOf(() -> homelab.get("/api/v1/me")));
    }

    @Test
    public void aKeycloakThatFailsSignsNobodyOut() throws Exception {
        signIn();
        now += 300_000;
        for (Answer answer : List.of(new Answer(500, "x"), new Answer(400, "{\"error\":\"invalid_client\"}"), new Answer(200, "<html>"), new Answer(200, "{}"))) {
            server.answers.put("/token", () -> answer);
            assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.get("/api/v1/me")));
            assertEquals("athlete@exemple.fr", homelab.name());
        }
        server.answers.clear();
        assertEquals(200, status("/api/v1/me"));
    }

    @Test
    public void signingOutForgetsAtOnceThenTellsKeycloak() throws Exception {
        signIn();
        Runnable telling = homelab.signOut();
        assertNull(homelab.name());
        assertNull(memory.text);
        assertEquals(0, server.count("/logout"));
        telling.run();
        assertEquals("refresh-1", server.last("/logout").fields.get("refresh_token"));

        signIn();
        telling = homelab.signOut();
        server.close();
        telling.run(); // no network: nothing more
        assertNull(memory.text);
    }

    @Test
    public void aSignOutThePhoneCannotDoFailsAndChangesNothing() throws Exception {
        signIn();
        String name = homelab.name();
        memory.stuck = true;
        assertThrows(IllegalStateException.class, homelab::signOut);
        assertEquals(name, homelab.name());
        assertNotNull(memory.text);
        assertEquals(0, server.count("/logout"));

        memory.stuck = false;
        homelab.signOut().run();
        assertNull(homelab.name());
        assertNull(memory.text);
        assertEquals(1, server.count("/logout"));
    }

    @Test
    public void signingOutWhileATokenIsRenewedKeepsNothing() throws Exception {
        signIn();
        now += 300_000;
        CountDownLatch asked = new CountDownLatch(1);
        CountDownLatch signedOut = new CountDownLatch(1);
        server.answers.put("/token", () -> {
            asked.countDown();
            signedOut.await();
            return server.tokens(server.claims());
        });
        ExecutorService thread = Executors.newSingleThreadExecutor();
        Future<Homelab.Problem> call = thread.submit(() -> problemOf(() -> homelab.get("/api/v1/me")));
        asked.await();
        homelab.signOut();
        signedOut.countDown();
        assertEquals(Homelab.Problem.SIGNED_OUT, call.get());
        thread.shutdown();
        assertNull(memory.text);
        assertNull(homelab.name());
        assertEquals("refresh-2", server.last("/logout").fields.get("refresh_token"));
    }

    @Test
    public void theTokenNeverFollowsToAnotherServer() throws Exception {
        signIn();
        try (Server other = new Server()) {
            server.answers.put("/api/v1/export", () -> new Answer(302, "", other.address + "/api/v1/export"));
            assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.get("/api/v1/export")));
            assertEquals(0, other.requests.size());
        }
        for (String path : List.of("", "/api/v1/", "/profile", "@elsewhere.test/api/v1/me", "/api/v1/../../x", "/api/v1/me#x", "/api/v1/a b", "https://elsewhere.test/api/v1/me")) {
            assertThrows(path, IllegalArgumentException.class, () -> homelab.get(path));
        }
        assertEquals(404, status("/api/v1/nothing?part=2"));
    }

    /** As a file that is read again from its start. */
    private static Homelab.Body body(String text) {
        byte[] bytes = text.getBytes(StandardCharsets.US_ASCII);
        return new Homelab.Body() {
            @Override
            public long size() {
                return bytes.length;
            }

            @Override
            public void writeTo(OutputStream to) throws IOException {
                to.write(bytes);
            }
        };
    }

    @Test
    public void sendsABodyWithItsHeadersAndAgainWithANewToken() throws Exception {
        signIn();
        server.answers.put("/api/v1/backups", () ->
            "Bearer access-1".equals(server.last("/api/v1/backups").token) ? new Answer(401, "{}") : new Answer(201, "{}"));
        Map<String, String> headers = Map.of("X-Sha256", "ab12", "Authorization", "Bearer of-somebody-else");
        assertEquals(201, homelab.send("POST", "/api/v1/backups", headers, body("the backup")).getResponseCode());
        Request sent = server.last("/api/v1/backups");
        assertEquals(List.of("POST", "Bearer access-2", "ab12", "the backup"), List.of(sent.method, sent.token, sent.sha256, sent.body));
        assertEquals(2, server.count("/api/v1/backups"));

        assertEquals(404, homelab.send("DELETE", "/api/v1/nothing", Map.of(), null).getResponseCode());
        assertEquals("DELETE", server.last("/api/v1/nothing").method);
    }

    @Test
    public void aBodyThatIsRefusedGivesTheAnswerOrTheProblem() throws Exception {
        signIn();
        for (int status : new int[] { 409, 413, 422 }) {
            server.answers.put("/api/v1/backups", () -> new Answer(status, "{}"));
            assertEquals(status, homelab.send("POST", "/api/v1/backups", Map.of(), body("x")).getResponseCode());
        }
        try (Server other = new Server()) {
            server.answers.put("/api/v1/backups", () -> new Answer(307, "", other.address + "/api/v1/backups"));
            assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.send("POST", "/api/v1/backups", Map.of(), body("x"))));
            assertEquals(0, other.requests.size());
        }
        homelab.signOut();
        assertEquals(Homelab.Problem.SIGNED_OUT, problemOf(() -> homelab.send("POST", "/api/v1/backups", Map.of(), body("x"))));
    }

    @Test
    public void thePagePostsToTheAddressesOfItsListAndReadsTheAnswer() throws Exception {
        signIn();
        server.answers.put("/api/v1/reports", () -> new Answer(429, "{\"error\":\"too_many_reports\"}"));
        Posts.Answer answer = Posts.send(homelab, Posts.To.of("report"), "{\"title\":\"Essai\"}");
        assertEquals(429, answer.status());
        assertEquals("{\"error\":\"too_many_reports\"}", answer.body());
        Request sent = server.last("/api/v1/reports");
        assertEquals(List.of("POST", "Bearer access-1", "{\"title\":\"Essai\"}"), List.of(sent.method, sent.token, sent.body));

        server.answers.put("/api/v1/reports", () -> new Answer(503, "{}"));
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> Posts.send(homelab, Posts.To.REPORT, "{}")));
        server.answers.put("/api/v1/reports", () -> new Answer(403, "{\"error\":\"not_a_member\"}"));
        assertEquals(Homelab.Problem.NOT_MEMBER, problemOf(() -> Posts.send(homelab, Posts.To.REPORT, "{}")));
        homelab.signOut();
        assertEquals(Homelab.Problem.SIGNED_OUT, problemOf(() -> Posts.send(homelab, Posts.To.REPORT, "{}")));
    }

    @Test
    public void theSwitchAndANewAthleteHaveTheirAddresses() throws Exception {
        signIn();
        server.answers.put("/api/v1/switch", () -> new Answer(409, "{\"error\":\"site_changed\"}"));
        Posts.Answer answer = Posts.send(homelab, Posts.To.of("switch"), "{\"copy\":\"c\",\"backup\":\"b\"}");
        assertEquals(409, answer.status());
        assertEquals("{\"error\":\"site_changed\"}", answer.body());
        assertEquals("/api/v1/athlete", Posts.To.of("athlete").path);
        assertEquals("/api/v1/movements", Posts.To.of("movement").path);
    }

    @Test
    public void thePageNamesNoAddressAndSendsNoLongText() {
        for (String to : new String[] { "", "/api/v1/reports", "https://example.test/api/v1/reports", "backups" }) {
            assertThrows(IllegalArgumentException.class, () -> Posts.To.of(to));
        }
        String large = "x".repeat(Posts.LONGEST + 1);
        assertThrows(IllegalArgumentException.class, () -> Posts.send(homelab, Posts.To.REPORT, large));
        assertEquals(0, server.requests.size());
    }

    private static boolean aBodyIsWatched() {
        return Thread.getAllStackTraces().keySet().stream().anyMatch(thread -> thread.getName().equals("chalker-body"));
    }

    @Test
    public void aBodyOfWhichNothingLeavesIsGivenUp() throws Exception {
        signIn();
        try (ServerSocket deaf = new ServerSocket(0, 50, InetAddress.getLoopbackAddress())) {
            deaf.setReceiveBufferSize(4096);
            // The same account, on a site that accepts the connection and reads nothing.
            homelab = new Homelab(server.address + "/realm", "http://localhost:" + deaf.getLocalPort(), RETURN, memory, () -> now);
            homelab.longestStall = 300;
            String large = "x".repeat(20_000_000);
            assertEquals(Homelab.Problem.OFFLINE, problemOf(() -> homelab.send("POST", "/api/v1/backups", Map.of(), body(large))));
        }
        assertFalse(aBodyIsWatched());
    }

    @Test
    public void aBodyThatStopsByItselfComesOutAsItIs() throws Exception {
        signIn();
        IOException stopped = new IOException("backups were turned off");
        Homelab.Body body = new Homelab.Body() {
            @Override
            public long size() {
                return 100_000;
            }

            @Override
            public void writeTo(OutputStream to) throws IOException {
                to.write(new byte[50_000]);
                throw stopped;
            }
        };
        assertSame(stopped, assertThrows(IOException.class, () -> homelab.send("POST", "/api/v1/backups", Map.of(), body)));
        assertFalse(aBodyIsWatched());
        assertEquals("athlete@exemple.fr", homelab.name());
    }

    @Test
    public void whatIsKeptButCannotBeReadIsNobody() throws Exception {
        signIn();
        for (String text : new String[] { null, "", "not json", "{\"session\":{}}", "[]" }) {
            memory.text = text;
            homelab = opened();
            assertNull(homelab.name());
            assertEquals(Homelab.Problem.SIGNED_OUT, problemOf(() -> homelab.get("/api/v1/me")));
        }
        assertEquals(Homelab.End.SIGNED_IN, signIn().end());
    }

    @Test
    public void tellsNoNetworkFromAServerThatDoesNotAnswer() throws Exception {
        assertEquals(Homelab.Problem.OFFLINE, Homelab.problemOf(new UnknownHostException()));
        assertEquals(Homelab.Problem.OFFLINE, Homelab.problemOf(new IOException(new UnknownHostException())));
        assertEquals(Homelab.Problem.UNAVAILABLE, Homelab.problemOf(new ConnectException("refused")));
        server.answers.put("/realm/.well-known/openid-configuration", () -> new Answer(503, ""));
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.begin(false)));
        server.answers.put("/realm/.well-known/openid-configuration", () -> new Answer(200, "{\"issuer\":\"https://elsewhere.test\"}"));
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.begin(false)));
        server.close();
        assertEquals(Homelab.Problem.UNAVAILABLE, problemOf(() -> homelab.begin(false)));
        assertNull(memory.text);
    }
}
