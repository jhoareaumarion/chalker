package eu.hoareaumarion.chalker;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.time.OffsetDateTime;
import java.time.format.DateTimeParseException;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.locks.ReentrantLock;
import java.util.function.BooleanSupplier;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/**
 * The backups that are made on their own (#1093): whether they are on, what the homelab confirmed, and one backup at a
 * time, whoever asks for it. It needs no screen, and nothing here is ever written to the log. What Android gives is in
 * {@link Phone}; when it runs, in {@link BackupWorker}.
 */
final class Backups {

    static final String ADDRESS = "/api/v1/backups";

    /** Why a backup was not made. The names are those of src/backup/phone.ts. */
    enum Problem {
        OFFLINE("offline", true),
        SIGNED_OUT("signed-out", false),
        /** The account is not in the group, or has no logbook on the site. */
        REFUSED("refused", false),
        /** They go to the account that turned them on, and another one is signed in. */
        OTHER_ACCOUNT("other-account", false),
        /** The newest one of the homelab is of another phone, which took over. */
        OTHER_PHONE("other-phone", false),
        /** The one to restore is no longer there. */
        GONE("gone", false),
        UNAVAILABLE("unavailable", true),
        /** It began to leave, and the homelab does not have all of it. */
        CUT("cut", true),
        /** The share of the athlete on the homelab. */
        FULL("full", false),
        TOO_LARGE("too-large", false),
        /** The storage of the phone. */
        NO_ROOM("no-room", true),
        /** The Android Keystore lost the key that protects the recovery key. */
        NO_KEY("no-key", false),
        FAILED("failed", true);

        final String code;
        /** Trying again soon may do, without the athlete. */
        final boolean passing;

        Problem(String code, boolean passing) {
            this.code = code;
            this.passing = passing;
        }
    }

    static final class Refused extends Exception {

        final Problem problem;

        Refused(Problem problem) {
            super(problem.code);
            this.problem = problem;
        }
    }

    /** A copy of the database that nobody changes, whole, and the mark of what it holds. */
    record Copy(File file, String mark) {}

    record Answer(int status, String text) {}

    /** One that the homelab has: `receivedAt` is by its clock. */
    record Stored(String id, String receivedAt, long size, String sha256) {}

    interface Phone {
        long now();

        /** The account that is signed in, or null. */
        String account();

        /** The recovery key, or null when it can no longer be read. */
        String key();

        /**
         * What the logbook holds, in a few numbers that change with any entry; null when there is no logbook.
         *
         * @param sql gives them, from src/storage/mark.ts
         */
        String mark(String sql) throws Exception;

        Copy copy(String sql) throws Exception;

        /** Deletes what {@link #copy} made. */
        void discard();

        /** Where the file of a backup is, until it is sent. */
        File sealed();

        Answer send(String method, String path, Map<String, String> headers, Homelab.Body body) throws Refused, IOException;

        /** What {@link #write} kept, or null. */
        String read();

        void write(String text);

        /** Tells the page, if there is one, that {@link Backups#view} changed. */
        void changed();

        void progress(long done, long total);
    }

    /**
     * What a page shows. `mark` is what the logbook held in the last one, null when this phone has not made it itself or
     * has restored one since.
     */
    record View(boolean on, String owner, Stored last, String mark, Problem failed, boolean running, long done, long total, long ended, boolean late) {}

    private static final long DAY = TimeUnit.DAYS.toMillis(1);
    /** Between two figures of the progress, in milliseconds. */
    private static final long STEP = 250;

    private final Phone phone;
    /** Held while a backup is made, sent or deleted. */
    private final ReentrantLock turn = new ReentrantLock(true);
    private volatile boolean erasing;
    /** The page is putting another logbook in place: no backup is made of either meanwhile. */
    private volatile boolean replacing;

    // What is kept, under the lock of this object.
    private boolean on;
    private long onSince;
    /** The account that turned them on: the logbook goes to no other, whoever signs in on this phone. */
    private String owner;
    /** The recovery key has made a backup: showing it again asks to unlock the phone. */
    private boolean keyUsed;
    private String markSql;
    /** The last one that the homelab confirmed, what the logbook held then, and whose it is. */
    private Stored last;
    private String lastMark;
    private String lastAccount;
    private long lastAt;
    /**
     * The newest one of the homelab, as this phone knows it: its own, or the one that was there when it restored. Any other
     * is of a phone that took over (docs/reference/backups-of-the-app.md).
     */
    private String seen;
    /** The next one leaves whatever the homelab has: the athlete chose this phone. */
    private boolean takesOver;
    /** What was sent last, and what the logbook held then: the homelab may have it without this phone having heard so. */
    private String sending;
    private String sendingMark;
    /**
     * A restore was about to change the logbook, which had this mark: whose backup, and the newest one there. Still kept
     * when the app starts again, it was stopped before {@link #restored}.
     */
    private String formerMark;
    private Stored restoring;
    private String restoringAccount;
    /** When a change that is in no backup was first seen; 0 without one. */
    private long changedSince;
    private Problem failed;
    private long checkedAt;

    // What is not.
    private boolean running;
    private long done;
    private long total;
    private long ended;

    Backups(Phone phone) {
        this.phone = phone;
        String text = phone.read();
        if (text == null) return;
        try {
            JSONObject all = new JSONObject(text);
            on = all.optBoolean("on");
            onSince = all.optLong("onSince");
            owner = all.optString("owner", null);
            keyUsed = all.optBoolean("keyUsed");
            seen = all.optString("seen", null);
            // Before the app knew of several phones, there was one.
            takesOver = all.optBoolean("takesOver", seen == null);
            sending = all.optString("sending", null);
            sendingMark = all.optString("sendingMark", null);
            markSql = all.optString("markSql", null);
            if (all.optJSONObject("restoring") instanceof JSONObject its) {
                restoring = stored(its);
                restoringAccount = its.getString("account");
                formerMark = its.optString("mark", null);
            }
            changedSince = all.optLong("changedSince");
            checkedAt = all.optLong("checkedAt");
            for (Problem one : Problem.values()) if (one.code.equals(all.optString("failed"))) failed = one;
            if (all.optJSONObject("last") instanceof JSONObject its) {
                last = stored(its);
                lastMark = its.optString("mark", null);
                lastAccount = its.getString("account");
                lastAt = its.optLong("at");
            }
        } catch (JSONException unreadable) {
            // as if they had never been on
        }
    }

    private synchronized void keep() {
        try {
            JSONObject all = new JSONObject()
                .put("on", on)
                .put("onSince", onSince)
                .put("owner", owner)
                .put("keyUsed", keyUsed)
                .put("seen", seen)
                .put("takesOver", takesOver)
                .put("sending", sending)
                .put("sendingMark", sendingMark)
                .put("markSql", markSql)
                .put("changedSince", changedSince)
                .put("checkedAt", checkedAt)
                .put("failed", failed == null ? null : failed.code);
            if (last != null) {
                all.put(
                    "last",
                    new JSONObject()
                        .put("id", last.id)
                        .put("receivedAt", last.receivedAt)
                        .put("size", last.size)
                        .put("mark", lastMark)
                        .put("account", lastAccount)
                        .put("at", lastAt)
                );
            }
            if (restoring != null) {
                all.put(
                    "restoring",
                    new JSONObject()
                        .put("id", restoring.id)
                        .put("receivedAt", restoring.receivedAt)
                        .put("size", restoring.size)
                        .put("account", restoringAccount)
                        .put("mark", formerMark)
                );
            }
            phone.write(all.toString());
        } catch (JSONException impossible) {
            throw new IllegalStateException(impossible);
        }
    }

    synchronized boolean isOn() {
        return on;
    }

    synchronized boolean keyUsed() {
        return keyUsed;
    }

    /** Another recovery key, that has made nothing yet; or the same one, typed again. */
    synchronized void keyIsNew(boolean typed) {
        keyUsed = typed;
        if (failed == Problem.NO_KEY) failed = null;
        keep();
    }

    /** The question that gives the mark is that of the tables of this version of the app. */
    void follow(String sql) {
        replacing = false; // by a page that is gone
        if (isRestoring()) {
            turn.lock();
            try {
                finishRestoring(); // with the former question, which gave the mark
            } finally {
                turn.unlock();
            }
        }
        ask(sql);
    }

    private synchronized void ask(String sql) {
        if (sql.equals(markSql)) return;
        // Another question gives another answer for the same logbook: the next backup is made for nothing, once.
        markSql = sql;
        keep();
    }

    /** `again`: as they were before {@link #turnOff}, for the same account. */
    void turnOn(boolean again) {
        synchronized (this) {
            if (!on) {
                if (!again || owner == null) {
                    owner = phone.account();
                    takesOver = true;
                }
                on = true;
                onSince = phone.now();
                changedSince = onSince;
                failed = null;
            }
            keyUsed = true;
            keep();
        }
        phone.changed();
    }

    /** « Sauvegarder ce téléphone »: another phone, if there is one, pauses at its next backup. */
    synchronized void takeOver() {
        takesOver = true;
        keep();
    }

    /**
     * The logbook is about to be replaced by that of a backup: one that is being made stops, and none starts until
     * {@link #restored} or {@link #notRestored}.
     */
    void restoring(String account, Stored newest) throws Exception {
        replacing = true;
        turn.lock();
        try {
            String sql;
            synchronized (this) {
                if (!on) return;
                sql = markSql;
            }
            String mark = phone.mark(sql);
            synchronized (this) {
                restoring = newest;
                restoringAccount = account;
                formerMark = mark;
                keep();
            }
        } catch (Exception failure) {
            replacing = false;
            throw failure;
        } finally {
            turn.unlock();
        }
    }

    /** It was not: the logbook is as it was. */
    synchronized void notRestored() {
        replacing = false;
        restoring = null;
        keep();
    }

    /** The logbook was replaced, and the backups could not go on from it now: they do at the next one. */
    void letGo() {
        replacing = false;
    }

    private synchronized boolean isRestoring() {
        return restoring != null;
    }

    /** The app was stopped around the moment when the logbook was replaced: what it holds says on which side. */
    private void finishRestoring() {
        String sql;
        synchronized (this) {
            if (restoring == null) return;
            sql = markSql;
        }
        String mark = null;
        try {
            mark = phone.mark(sql);
        } catch (Exception unreadable) {
            // as if it had not been replaced
        }
        synchronized (this) {
            if (mark == null || mark.equals(formerMark)) {
                restoring = null;
                keep();
            } else {
                goOnFrom(restoringAccount, restoring, mark);
            }
        }
    }

    /**
     * The logbook of this phone is now that of a backup: they are on, with the key that opened it. Nothing leaves before a
     * change, so that an old one restored by mistake does not take the place of a good one of the same day.
     *
     * @param newest the first one of the list that it was chosen from
     */
    void restored(String account, Stored newest) throws Exception {
        turn.lock(); // one that is being made holds the former logbook
        try {
            if (!account.equals(phone.account())) throw new Refused(Problem.OTHER_ACCOUNT);
            String sql;
            synchronized (this) {
                sql = markSql;
            }
            String mark = phone.mark(sql);
            goOnFrom(account, newest, mark);
        } finally {
            replacing = false;
            turn.unlock();
        }
        phone.changed();
    }

    private synchronized void goOnFrom(String account, Stored newest, String mark) {
        // One that this phone made since the list was read is newer.
        boolean ours = last != null && account.equals(lastAccount) && last.id.equals(seen);
        if (!ours || millis(last.receivedAt) < millis(newest.receivedAt)) last = newest;
        seen = last.id;
        takesOver = false;
        // One that was stopped may have arrived all the same: ours, and no reason to send this logbook.
        if (sending != null) sendingMark = mark;
        lastMark = mark;
        lastAccount = account;
        lastAt = 0;
        owner = account;
        on = true;
        onSince = phone.now();
        changedSince = 0;
        checkedAt = onSince;
        failed = null;
        keyUsed = true;
        restoring = null;
        keep();
    }

    /**
     * Those that were made stay, or go when `erase`: they go first, and a failure leaves the backups on. Waits for the
     * one that is being made to stop.
     */
    void turnOff(boolean erase) throws Refused {
        if (erase) {
            erasing = true;
            turn.lock();
            try {
                for (Stored one : ask()) {
                    int status = sent("DELETE", ADDRESS + "/" + one.id, Map.of(), null).status;
                    if (status != 204 && status != 404) throw new Refused(Problem.UNAVAILABLE);
                }
                off(true);
            } finally {
                erasing = false;
                turn.unlock();
            }
        } else {
            off(false);
            turn.lock(); // the one that is being made sees it, and stops
            turn.unlock();
        }
        phone.changed();
    }

    private synchronized void off(boolean erased) {
        on = false;
        failed = null;
        changedSince = 0;
        if (erased) {
            last = null;
            owner = null; // nothing of theirs is left there
        }
        keep();
    }

    /** As if they had never been on, once they are off. What a backup under way had written goes too. */
    void forget() {
        turn.lock();
        try {
            phone.discard();
            File sealed = phone.sealed();
            sealed.delete();
            new File(sealed.getPath() + ".partial").delete();
            synchronized (this) {
                onSince = 0;
                owner = null;
                last = null;
                lastMark = null;
                lastAccount = null;
                lastAt = 0;
                seen = null;
                takesOver = false;
                sending = null;
                sendingMark = null;
                restoring = null;
                keyUsed = false;
                checkedAt = 0;
                keep();
            }
        } finally {
            turn.unlock();
        }
        phone.changed();
    }

    /** Whether it is time to look again, when the app opens: Android may have kept the night from coming. */
    synchronized boolean isOverdue() {
        long since = phone.now() - checkedAt;
        return on && (since < 0 || since > DAY + TimeUnit.HOURS.toMillis(2));
    }

    /** What the homelab has, the last received first. What is shown as the last one follows it. */
    List<Stored> list() throws Refused {
        Stored before;
        synchronized (this) {
            before = last;
        }
        List<Stored> all = ask();
        boolean changed;
        synchronized (this) {
            // A backup that was confirmed meanwhile may not be in the answer.
            changed = last == before && follow(all);
        }
        if (changed) phone.changed();
        return all;
    }

    private synchronized boolean follow(List<Stored> all) {
        if (!on || replacing || isConfirmedBy(all) || !isOfAnotherPhone(all)) return adopt(all);
        pause(all);
        return true;
    }

    /** Another phone took over: its backups hold nothing of this one, whose last one may have gone. */
    private synchronized void pause(List<Stored> there) {
        failed = Problem.OTHER_PHONE;
        if (last != null && there.stream().noneMatch(one -> one.id.equals(last.id))) last = null;
        keep();
    }

    /** Those of whoever is signed in, to restore one: they say nothing of the backups of this phone. */
    List<Stored> restorable() throws Refused {
        try {
            return read(phone.send("GET", ADDRESS, Map.of(), null));
        } catch (IOException cut) {
            throw new Refused(Problem.CUT);
        }
    }

    /** The last one that was confirmed may have gone since, when the account was reset on the site. */
    private synchronized boolean adopt(List<Stored> all) {
        String account = phone.account();
        if (last == null && all.isEmpty()) return false;
        if (last != null && lastAccount.equals(account) && all.stream().anyMatch(one -> one.id.equals(last.id))) return false;
        last = all.isEmpty() || account == null ? null : all.get(0);
        lastMark = null; // made by another phone, or by this one before the backups were turned off
        lastAccount = account;
        lastAt = 0;
        keep();
        return true;
    }

    /** The last one of the account that they go to. */
    private synchronized Stored mine() {
        return last != null && lastAccount.equals(owner) ? last : null;
    }

    private synchronized boolean isOthers(String account) {
        return account != null && owner != null && !account.equals(owner);
    }

    View view() {
        boolean late = isLate();
        boolean keyLost = isOn() && phone.key() == null;
        synchronized (this) {
            String account = phone.account();
            Problem paused = keyLost ? Problem.NO_KEY : account == null ? Problem.SIGNED_OUT : isOthers(account) ? Problem.OTHER_ACCOUNT : null;
            // Over once the right account is back: the next try says the rest.
            Problem before = failed == Problem.OTHER_ACCOUNT ? null : failed;
            Problem problem = on && paused != null ? paused : before;
            return new View(on, owner, mine(), mine() != null && lastAt > 0 ? lastMark : null, problem, running, done, total, ended, late);
        }
    }

    /**
     * More than 7 days without a backup, and something to lose. After a break, the first entry has a day: that of the
     * backup of the night.
     */
    private boolean isLate() {
        long now = phone.now();
        long since;
        String sql;
        synchronized (this) {
            if (!on) return false;
            since = mine() == null ? onSince : millis(last.receivedAt);
            sql = markSql;
        }
        if (now - since < 6 * DAY) return false;
        try {
            notice(phone.mark(sql));
        } catch (Exception unreadable) {
            // What is known of it stays.
        }
        synchronized (this) {
            return changedSince > 0 && now - since > 7 * DAY && now - changedSince > DAY;
        }
    }

    /** Notes since when the logbook has something that is in no backup. */
    private synchronized boolean notice(String mark) {
        boolean changed = mark != null && !(mine() != null && mark.equals(lastMark));
        long now = phone.now();
        long before = changedSince;
        if (!changed) changedSince = 0;
        else if (changedSince == 0 || changedSince > now) changedSince = now; // the clock went back
        if (before != changedSince) keep();
        return changed;
    }

    /**
     * Makes a backup and sends it, when something changed since the last one or when the athlete asks.
     *
     * @param asked when they did; 0 when nobody did
     * @param stopped Android wants it to end
     * @return whether to try again soon
     */
    boolean run(long asked, BooleanSupplier stopped) {
        BooleanSupplier over = () -> stopped.getAsBoolean() || erasing || replacing || !isOn();
        turn.lock();
        try {
            if (!replacing) finishRestoring();
            if (over.getAsBoolean()) return false;
            synchronized (this) {
                running = true;
            }
            progress(0, 0);
            phone.changed();
            Problem problem = null;
            try {
                make(asked, over);
            } catch (Refused refused) {
                problem = refused.problem;
            } catch (Exception failure) {
                problem = isFull(failure) ? Problem.NO_ROOM : Problem.FAILED;
            }
            synchronized (this) {
                running = false;
                ended++;
                if (erasing || replacing || !on) return false;
                failed = problem;
                if (problem == null) checkedAt = phone.now();
                keep();
            }
            return problem != null && problem.passing;
        } finally {
            synchronized (this) {
                running = false;
            }
            turn.unlock();
            phone.changed();
        }
    }

    private void make(long asked, BooleanSupplier over) throws Exception {
        String account = phone.account();
        if (account == null) throw new Refused(Problem.SIGNED_OUT);
        if (isOthers(account)) throw new Refused(Problem.OTHER_ACCOUNT);
        String sql;
        synchronized (this) {
            sql = markSql;
        }
        String mark = phone.mark(sql);
        if (mark == null) return; // nothing to lose, and an empty one would push out a good one
        boolean changed = notice(mark);
        boolean mine;
        boolean since;
        synchronized (this) {
            mine = last != null && account.equals(lastAccount);
            since = asked != 0 && lastAt >= asked;
        }
        if (mine && !changed && since) return;
        // Asking also keeps the sign-in alive, which ends after 30 days without use.
        List<Stored> there;
        try {
            there = ask();
        } catch (Refused refused) {
            if (mine && !changed && asked == 0 && refused.problem.passing) return; // nothing says that it went
            throw refused;
        }
        if (isConfirmedBy(there)) changed = notice(mark);
        if (isOfAnotherPhone(there)) {
            pause(there);
            throw new Refused(Problem.OTHER_PHONE);
        }
        adopt(there);
        synchronized (this) {
            // The newest one there is ours, and has everything.
            boolean whole = !changed && lastMark != null && !there.isEmpty() && there.get(0).id.equals(last.id);
            if (whole && asked == 0) {
                seen = last.id;
                takesOver = false;
                keep();
                return;
            }
        }

        String key = phone.key();
        if (key == null) throw new Refused(Problem.NO_KEY);
        File sealed = phone.sealed();
        try {
            byte[] sha256;
            Copy copy;
            try {
                copy = phone.copy(sql);
                if (over.getAsBoolean()) throw new Refused(Problem.CUT);
                sha256 = BackupFile.seal(copy.file, key, sealed);
            } finally {
                phone.discard();
            }
            if (over.getAsBoolean()) throw new Refused(Problem.CUT);
            synchronized (this) {
                sending = hexadecimal(sha256);
                sendingMark = copy.mark;
                keep();
            }
            Stored stored = send(sealed, hexadecimal(sha256), over);
            // Someone signed in meanwhile: nothing says whose it became.
            if (!account.equals(phone.account())) throw new Refused(Problem.UNAVAILABLE);
            synchronized (this) {
                if (owner == null) owner = account;
                confirmed(stored, copy.mark, account);
                lastAt = phone.now();
                changedSince = 0;
                keep();
            }
        } finally {
            sealed.delete();
        }
    }

    private synchronized void confirmed(Stored stored, String mark, String account) {
        last = stored;
        lastMark = mark;
        lastAccount = account;
        seen = stored.id;
        takesOver = false;
        sending = null;
        sendingMark = null;
    }

    /** The homelab has the last one that was sent, though its answer never came: the app was stopped, or the network cut. */
    private synchronized boolean isConfirmedBy(List<Stored> there) {
        if (sending == null || there.isEmpty() || !sending.equalsIgnoreCase(there.get(0).sha256)) return false;
        confirmed(there.get(0), sendingMark, phone.account());
        keep();
        return true;
    }

    /** None at all is not another phone: they were erased, or the account was reset on the site. */
    private synchronized boolean isOfAnotherPhone(List<Stored> there) {
        return !takesOver && !there.isEmpty() && !there.get(0).id.equals(seen);
    }

    private List<Stored> ask() throws Refused {
        return read(sent("GET", ADDRESS, Map.of(), null));
    }

    private static List<Stored> read(Answer answer) throws Refused {
        if (answer.status != 200) throw new Refused(Problem.UNAVAILABLE);
        try {
            JSONArray backups = new JSONObject(answer.text).getJSONArray("backups");
            List<Stored> all = new ArrayList<>();
            for (int at = 0; at < backups.length(); at++) all.add(stored(backups.getJSONObject(at)));
            return all;
        } catch (JSONException | DateTimeParseException unreadable) {
            throw new Refused(Problem.UNAVAILABLE);
        }
    }

    /** It is there once the homelab says that it has these very bytes, and not before. */
    private Stored send(File file, String sha256, BooleanSupplier over) throws Refused {
        long size = file.length();
        progress(0, size);
        Homelab.Body body = new Homelab.Body() {
            @Override
            public long size() {
                return size;
            }

            @Override
            public void writeTo(OutputStream to) throws IOException {
                try (InputStream from = new FileInputStream(file)) {
                    byte[] some = new byte[1 << 16];
                    long sent = 0;
                    long told = System.nanoTime();
                    for (int read; (read = from.read(some)) != -1; ) {
                        if (over.getAsBoolean()) throw new IOException("Stopped");
                        to.write(some, 0, read);
                        sent += read;
                        if (System.nanoTime() - told < TimeUnit.MILLISECONDS.toNanos(STEP)) continue;
                        told = System.nanoTime();
                        progress(sent, size);
                    }
                }
            }
        };
        Map<String, String> headers = Map.of(
            "Content-Type",
            "application/octet-stream",
            "Chalker-Backup-Format",
            String.valueOf(BackupFile.FORMAT),
            "Chalker-Backup-Sha256",
            sha256
        );
        Answer answer = sent("POST", ADDRESS, headers, body);
        switch (answer.status) {
            case 201 -> {}
            case 408, 422 -> throw new Refused(Problem.CUT);
            case 409 -> throw new Refused(Problem.FULL);
            case 413 -> throw new Refused(Problem.TOO_LARGE);
            default -> throw new Refused(Problem.UNAVAILABLE);
        }
        try {
            JSONObject its = new JSONObject(answer.text);
            if (its.getLong("size") != size || !sha256.equalsIgnoreCase(its.getString("sha256"))) throw new Refused(Problem.CUT);
            return stored(its);
        } catch (JSONException | DateTimeParseException unreadable) {
            throw new Refused(Problem.UNAVAILABLE);
        }
    }

    private Answer sent(String method, String path, Map<String, String> headers, Homelab.Body body) throws Refused {
        // Another account may have signed in since the backup began; and what it has is not ours to delete.
        if ((isOn() || method.equals("DELETE")) && isOthers(phone.account())) throw new Refused(Problem.OTHER_ACCOUNT);
        try {
            return phone.send(method, path, headers, body);
        } catch (IOException cut) {
            throw new Refused(Problem.CUT);
        }
    }

    private void progress(long done, long total) {
        synchronized (this) {
            this.done = done;
            this.total = total;
        }
        phone.progress(done, total);
    }

    /** With a date that can be read. */
    private static Stored stored(JSONObject its) throws JSONException {
        Stored one = new Stored(its.getString("id"), its.getString("receivedAt"), its.getLong("size"), its.optString("sha256", null));
        // It becomes a part of an address.
        if (!one.id.matches("[0-9A-Za-z-]{1,64}")) throw new JSONException("Not an identifier");
        millis(one.receivedAt);
        return one;
    }

    private static long millis(String instant) {
        return OffsetDateTime.parse(instant).toInstant().toEpochMilli();
    }

    static String hexadecimal(byte[] bytes) {
        StringBuilder text = new StringBuilder();
        for (byte one : bytes) text.append(String.format("%02x", one));
        return text.toString();
    }

    /** Android and SQLite each have their words for a storage that is full. */
    static boolean isFull(Throwable failure) {
        for (Throwable cause = failure; cause != null; cause = cause.getCause()) {
            String text = String.valueOf(cause.getMessage());
            if (text.contains("ENOSPC") || text.contains("No space left") || text.contains("disk is full")) return true;
            if (cause.getClass().getSimpleName().equals("SQLiteFullException")) return true;
        }
        return false;
    }
}
