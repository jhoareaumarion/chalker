package eu.hoareaumarion.chalker;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

import org.junit.Test;

public class RunCardsTest {

    /** A rest of 90 s of which 30 are done, then a plank of 30 s, then a set that waits. The page's clock says 1,000,000. */
    private static final String REST = """
        {"run": "s1", "again": true, "channels": {"run": "Séance en cours", "end": "Fin d’un chrono"}, "late": "Ouvre Chalker",
         "cards": [
          {"at": 1000000, "key": "a", "title": "Repos, puis Plank", "text": "Plank · 0:30", "chip": null, "isOngoing": true,
           "clock": {"counts": "down", "from": 970000, "to": 1060000}, "bar": {"done": 30000, "total": 90000, "moves": true},
           "buttons": [{"press": "pause", "text": "Pause"}, {"press": "main", "text": "Passer"}]},
          {"at": 1060000, "key": "b", "title": "Plank", "text": "", "chip": null, "isOngoing": true,
           "clock": {"counts": "down", "from": 1060000, "to": 1090000}, "bar": {"done": 0, "total": 30000, "moves": true},
           "buttons": []},
          {"at": 1090000, "key": "c", "title": "Back squat", "text": "", "chip": "À toi", "isOngoing": true, "clock": null,
           "bar": null, "buttons": []}],
         "rings": [
          {"at": 1060000, "alert": {"title": "Repos terminé", "text": "À toi : Plank"}},
          {"at": 1090000, "alert": null}]}
        """;
    /** The phone started 5 s ago. */
    private static final long START = 5_000;

    private static RunCards rest() {
        return RunCards.read(REST, START - 1_000_000);
    }

    @Test
    public void aCardStaysUntilTheInstantOfTheNextOne() {
        RunCards cards = rest();
        assertEquals("a", cards.cardAt(START).key);
        assertEquals("a", cards.cardAt(START + 59_999).key);
        assertEquals("b", cards.cardAt(START + 60_000).key);
        assertEquals("c", cards.cardAt(START + 3_600_000).key);
        assertEquals("a", cards.cardAt(0).key);
    }

    @Test
    public void aRingIsGivenOnceAndEvenLate() {
        RunCards cards = rest();
        assertTrue(cards.due(START + 59_999).isEmpty());
        assertEquals("Repos terminé", cards.due(START + 60_000).get(0).title);
        assertTrue(cards.due(START + 60_001).isEmpty());
        assertNull(cards.due(START + 200_000).get(0).title);
        // The phone was kept busy: both are due.
        assertEquals(2, rest().due(START + 200_000).size());
    }

    @Test
    public void thePhoneSleepsOnceNothingIsToCome() {
        RunCards cards = rest();
        assertEquals(Long.valueOf(START + 60_000), cards.nextAt(START));
        assertEquals(Long.valueOf(START + 90_000), cards.lastAt(START));
        cards.due(START + 60_000);
        assertEquals(Long.valueOf(START + 90_000), cards.nextAt(START + 60_000));
        cards.due(START + 90_000);
        assertNull(cards.nextAt(START + 90_000));
        assertNull(cards.lastAt(START + 90_000));
    }

    @Test
    public void theBarMovesWithTheTimeAndStopsAtItsEnd() {
        RunCards.Card card = rest().cardAt(START);
        assertEquals(30_000, card.doneAt(START));
        assertEquals(60_000, card.doneAt(START + 30_000));
        assertEquals(90_000, card.doneAt(START + 100_000));
        assertEquals(START + 60_000, card.to);
        card.moves = false;
        assertEquals(30_000, card.doneAt(START + 30_000));
    }

    @Test
    public void aCardWithoutTimeHasNeitherClockNorBar() {
        RunCards.Card card = rest().cardAt(START + 90_000);
        assertFalse(card.hasClock);
        assertFalse(card.hasBar);
        assertEquals("À toi", card.chip);
        assertNull(rest().cardAt(START).chip);
        assertEquals("pause", rest().cardAt(START).buttons.get(0).press);
    }

    @Test
    public void whatCannotBeReadIsRefused() {
        for (String shown : new String[] { "", "{}", REST.replace("\"cards\"", "\"other\""), REST.replace("\"key\": \"b\",", "") }) {
            assertThrows(IllegalArgumentException.class, () -> RunCards.read(shown, 0));
        }
    }
}
