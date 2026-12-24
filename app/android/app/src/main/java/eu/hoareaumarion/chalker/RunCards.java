package eu.hoareaumarion.chalker;

import java.util.ArrayList;
import java.util.List;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * What the notification of a run shows, and when the phone rings, as the page worked it out (app/src/run/cards.ts). It
 * only says what is due at an instant: the steps of a run are decided in the page alone.
 *
 * The instants are those of a clock that nobody sets, the time since the phone started: `read` moves them there. It is
 * kept in memory only, as it says what the athlete does.
 */
final class RunCards {

    static final class Card {

        long at;
        String key;
        String title;
        String text;
        /** Null for the time, or the icon alone. */
        String chip;
        boolean hasClock;
        boolean countsUp;
        long from;
        long to;
        boolean hasBar;
        long done;
        long total;
        boolean moves;
        boolean isOngoing;
        final List<Button> buttons = new ArrayList<>();

        /** How much of the bar is done, in ms. */
        long doneAt(long now) {
            return Math.max(0, Math.min(total, moves ? done + now - at : done));
        }
    }

    static final class Button {

        String press;
        String text;
    }

    static final class Ring {

        long at;
        /** Null for a beep alone. */
        String title;
        String text;
    }

    final String run;
    final String runChannel;
    final String endChannel;
    /** What a card says when the page does not answer a button. */
    final String late;
    private final List<Card> cards = new ArrayList<>();
    private final List<Ring> rings = new ArrayList<>();
    private int rung = 0;

    private RunCards(JSONObject shown, long shift) throws JSONException {
        run = shown.getString("run");
        runChannel = shown.getJSONObject("channels").getString("run");
        endChannel = shown.getJSONObject("channels").getString("end");
        late = shown.getString("late");
        JSONArray given = shown.getJSONArray("cards");
        for (int i = 0; i < given.length(); i++) cards.add(card(given.getJSONObject(i), shift));
        if (cards.isEmpty()) throw new JSONException("No card");
        JSONArray heard = shown.getJSONArray("rings");
        for (int i = 0; i < heard.length(); i++) {
            JSONObject one = heard.getJSONObject(i);
            Ring ring = new Ring();
            ring.at = one.getLong("at") + shift;
            if (!one.isNull("alert")) {
                ring.title = one.getJSONObject("alert").getString("title");
                ring.text = one.getJSONObject("alert").getString("text");
            }
            rings.add(ring);
        }
    }

    /**
     * @param shift what is added to an instant of the page, in ms since 1970, to have it on the clock used here
     * @throws IllegalArgumentException when it cannot be read
     */
    static RunCards read(String shown, long shift) {
        try {
            return new RunCards(new JSONObject(shown), shift);
        } catch (JSONException error) {
            throw new IllegalArgumentException("The cards cannot be read", error);
        }
    }

    private static Card card(JSONObject given, long shift) throws JSONException {
        Card card = new Card();
        card.at = given.getLong("at") + shift;
        card.key = given.getString("key");
        card.title = given.getString("title");
        card.text = given.getString("text");
        card.chip = given.isNull("chip") ? null : given.getString("chip");
        card.isOngoing = given.getBoolean("isOngoing");
        if (!given.isNull("clock")) {
            JSONObject clock = given.getJSONObject("clock");
            card.hasClock = true;
            card.countsUp = clock.getString("counts").equals("up");
            card.from = clock.getLong("from") + shift;
            card.to = clock.getLong("to") + shift;
        }
        if (!given.isNull("bar")) {
            JSONObject bar = given.getJSONObject("bar");
            card.hasBar = true;
            card.done = bar.getLong("done");
            card.total = bar.getLong("total");
            card.moves = bar.getBoolean("moves");
        }
        JSONArray buttons = given.getJSONArray("buttons");
        for (int i = 0; i < buttons.length(); i++) {
            Button button = new Button();
            button.press = buttons.getJSONObject(i).getString("press");
            button.text = buttons.getJSONObject(i).getString("text");
            card.buttons.add(button);
        }
        return card;
    }

    Card cardAt(long now) {
        Card shown = cards.get(0);
        for (Card card : cards) if (card.at <= now) shown = card;
        return shown;
    }

    /** The rings due by now that were not given yet, the oldest first. */
    List<Ring> due(long now) {
        List<Ring> due = new ArrayList<>();
        while (rung < rings.size() && rings.get(rung).at <= now) due.add(rings.get(rung++));
        return due;
    }

    /** The next card or ring after now; null when nothing changes any more. */
    Long nextAt(long now) {
        Long next = null;
        for (Card card : cards) if (card.at > now && (next == null || card.at < next)) next = card.at;
        for (Ring ring : rings.subList(rung, rings.size())) if (next == null || ring.at < next) next = ring.at;
        return next;
    }

    /** The last card or ring, until which the phone stays awake; null when all are past. */
    Long lastAt(long now) {
        long last = now;
        for (Card card : cards) last = Math.max(last, card.at);
        for (Ring ring : rings) last = Math.max(last, ring.at);
        return last > now ? last : null;
    }
}
