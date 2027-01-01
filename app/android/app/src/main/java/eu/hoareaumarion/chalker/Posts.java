package eu.hoareaumarion.chalker;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.nio.charset.StandardCharsets;
import java.util.Map;

/**
 * What the page sends to Chalker. It names one of the addresses of {@link To}, never an address of its own, and gives a
 * JSON text, of which nothing is written to the log. The token stays in {@link Homelab}. Every call may wait for the
 * network.
 */
final class Posts {

    /** The only addresses that can be posted to. The names are those of src/account/phone.ts. */
    enum To {
        REPORT("report", "/api/v1/reports"),
        /** A movement the athlete added, whose data is asked for (#1390). */
        MOVEMENT("movement", "/api/v1/movements"),
        /** The app becomes the logbook, in place of the site (#1139). */
        SWITCH("switch", "/api/v1/switch"),
        /** A new athlete, who never had a logbook on the site. */
        ATHLETE("athlete", "/api/v1/athlete");

        final String code;
        final String path;

        To(String code, String path) {
            this.code = code;
            this.path = path;
        }

        static To of(String code) {
            for (To one : values()) if (one.code.equals(code)) return one;
            throw new IllegalArgumentException("Not an address that is posted to");
        }
    }

    /** In bytes, of what is sent. */
    static final int LONGEST = 64 * 1024;
    /** In bytes: what an answer says beyond is not read. */
    private static final int ANSWER = 8 * 1024;

    /** Any answer that is not a {@link Homelab.Problem}. */
    record Answer(int status, String body) {}

    private Posts() {}

    static Answer send(Homelab homelab, To to, String json) throws Homelab.Refused {
        byte[] bytes = json.getBytes(StandardCharsets.UTF_8);
        if (bytes.length > LONGEST) throw new IllegalArgumentException("Too long to be sent");
        Homelab.Body body = new Homelab.Body() {
            @Override
            public long size() {
                return bytes.length;
            }

            @Override
            public void writeTo(OutputStream out) throws IOException {
                out.write(bytes);
            }
        };
        HttpURLConnection connection;
        try {
            connection = homelab.send("POST", to.path, Map.of("Content-Type", "application/json; charset=utf-8"), body);
        } catch (IOException impossible) {
            throw new IllegalStateException(impossible); // the body is in memory
        }
        try {
            int status = connection.getResponseCode();
            try (InputStream in = status < 400 ? connection.getInputStream() : connection.getErrorStream()) {
                return new Answer(status, in == null ? "" : start(in));
            }
        } catch (IOException cut) {
            // The server may have done what it was asked.
            throw new Homelab.Refused(Homelab.Problem.OFFLINE);
        } finally {
            connection.disconnect();
        }
    }

    private static String start(InputStream in) throws IOException {
        ByteArrayOutputStream all = new ByteArrayOutputStream();
        byte[] piece = new byte[1024];
        for (int size; all.size() < ANSWER && (size = in.read(piece, 0, Math.min(piece.length, ANSWER - all.size()))) != -1; ) {
            all.write(piece, 0, size);
        }
        return all.toString("UTF-8");
    }
}
