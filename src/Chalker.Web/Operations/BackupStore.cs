using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>All the server knows of a backup, besides its athlete.</summary>
internal sealed record Backup(Guid Id, DateTimeOffset ReceivedAt, long Size, int Format, string Sha256);

/// <summary>
/// The encrypted backups of the phones (#1092, ADR 0066), one file each on a volume of their own:
/// <c>{athlete}/{backup}.backup</c>, named from identifiers of the server only. The file starts with its format version (4 bytes),
/// the time it was received (8 bytes) and its SHA-256 (32 bytes), then holds the bytes received, which the server cannot
/// read. Its identifier, a UUID version 7, gives the order of arrival, whatever the clock said. A file has its final name once
/// it is complete, checked and on the disk, and is never changed after.
/// <para>Every error of the volume is an exception, answered 503: a backup that cannot be seen is never said not to exist.</para>
/// </summary>
internal sealed class BackupStore(ChalkerSettings settings, TimeProvider time, ILogger<BackupStore> logger)
{
    private const int HeaderSize = sizeof(int) + sizeof(long) + SHA256.HashSizeInBytes;
    private const string Complete = ".backup";

    /// <summary>At the root of the volume, an upload under way: <c>{identifier}.partial</c>.</summary>
    private const string Partial = ".partial";

    /// <summary>At the root of the volume, an athlete who resets their account: <c>{athlete}.reset</c>, until their folder is gone.</summary>
    private const string Reset = ".reset";

    /// <summary>Age at which a partial file or a mark is what a stopped process left: far more than an upload or a reset lasts.</summary>
    private static readonly TimeSpan Abandoned = TimeSpan.FromDays(1);

    /// <summary>The longest a phone may send nothing. The server's own limit is an average, which a large part received satisfies for hours.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, byte> _receiving = new();

    private BackupSettings Settings => settings.Backups ?? throw new InvalidOperationException("Backups are not configured.");

    /// <summary>
    /// Reads a backup to the end, then stores it and removes those the rotation no longer keeps. Null with the status that
    /// says why when it is refused: whatever was there before is then untouched.
    /// </summary>
    public async Task<(Backup? Stored, int Status)> Receive(ChalkerDbContext db, Guid athlete, int format, byte[] sha256, Stream body, TimeZoneInfo zone, CancellationToken cancellation)
    {
        // One at a time: uploads under way would otherwise take more of the volume than an athlete's share.
        if (!_receiving.TryAdd(athlete, 0))
        {
            return (null, StatusCodes.Status429TooManyRequests);
        }

        var partial = Path.Combine(Settings.Path, Guid.CreateVersion7(time.GetUtcNow()) + Partial);
        try
        {
            await RemoveAbandoned(db, cancellation);
            if (await Locked<long?>(db, athlete, null, () => Rotate(athlete, time.GetUtcNow(), zone).Room, cancellation) is not { } room)
            {
                return (null, StatusCodes.Status403Forbidden);
            }

            var limit = Math.Min(Settings.MaxBytes, room);
            if (limit <= 0)
            {
                return (null, StatusCodes.Status409Conflict);
            }

            var (size, actual, receivedAt) = await Write(partial, format, sha256, body, limit, cancellation);
            if (size > limit)
            {
                return (null, limit == Settings.MaxBytes ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status409Conflict);
            }

            if (size == 0 || !actual.AsSpan().SequenceEqual(sha256))
            {
                return (null, StatusCodes.Status422UnprocessableEntity);
            }

            return await Locked(db, athlete, (null, StatusCodes.Status403Forbidden), () => Keep(athlete, partial, size, format, receivedAt, sha256, zone), cancellation);
        }
        finally
        {
            Remove(partial);
            _receiving.TryRemove(athlete, out _);
        }
    }

    /// <summary>The athlete's backups, the last received first.</summary>
    public Task<List<Backup>> List(ChalkerDbContext db, Guid athlete, CancellationToken cancellation) =>
        Locked(
            db,
            athlete,
            [],
            () => Files(athlete),
            cancellation);

    /// <summary>One backup of the athlete, for whoever already holds their row (the switch): it cannot go before the commit.</summary>
    public Backup? OfHeld(Guid athlete, Guid id) => Files(athlete).Find(b => b.Id == id);

    /// <summary>
    /// The last backup of the athlete that was received since their switch and is still whole: its content is read to the end
    /// and compared with its SHA-256 (#1141). For whoever already holds their row: it cannot go before the commit. A backup
    /// that came before the one the switch named does not count, whatever the clock said. Null when there is none.
    /// </summary>
    public async Task<Backup?> WholeSinceOfHeld(Guid athlete, DateTimeOffset switchedAt, Guid? switchedWith, CancellationToken cancellation)
    {
        foreach (var backup in Files(athlete).Where(b => b.Size > 0 && b.ReceivedAt > switchedAt && b.Id.CompareTo(switchedWith ?? Guid.Empty) > 0))
        {
            var (_, content) = Open(athlete, backup.Id);
            await using (content)
            {
                // Its header is read: what is left is the bytes received.
                if (Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellation)) == backup.Sha256)
                {
                    return backup;
                }
            }
        }

        return null;
    }

    /// <summary>One backup of the athlete, its content ready to be read; null when they have none of this identifier.</summary>
    public (Backup Backup, Stream Content)? Find(Guid athlete, Guid id)
    {
        try
        {
            return Open(athlete, id);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            CheckVolume();
            return null;
        }
    }

    /// <summary>False when the athlete has no backup of this identifier.</summary>
    public Task<bool> Delete(ChalkerDbContext db, Guid athlete, Guid id, CancellationToken cancellation) =>
        Locked(
            db,
            athlete,
            false,
            () =>
            {
                var path = PathOf(athlete, id);
                var found = Paths(athlete).Contains(path);
                if (found)
                {
                    File.Delete(path);
                }

                return found;
            },
            cancellation);

    /// <summary>
    /// Before an account is reset (#554): notes on the volume that its backups are to go, or fails, and nothing must be reset.
    /// The mark alone removes nothing: <see cref="RemoveAbandoned"/> drops it if the athlete is still there.
    /// </summary>
    public async Task MarkForReset(ChalkerDbContext db, Guid athlete, CancellationToken cancellation)
    {
        if (settings.Backups is not null)
        {
            await Locked(
                db,
                athlete,
                false,
                () =>
                {
                    Files(athlete);
                    File.WriteAllBytes(MarkOf(athlete), []);
                    return true;
                },
                cancellation);
        }
    }

    /// <summary>
    /// When nothing was reset. Not when the commit failed: it may have been done. A mark that stays goes with
    /// <see cref="RemoveAbandoned"/>.
    /// </summary>
    public void UnmarkForReset(Guid athlete)
    {
        if (settings.Backups is not null)
        {
            Remove(MarkOf(athlete));
        }
    }

    /// <summary>
    /// Once the reset is committed: no backup can come any more, see <see cref="Locked"/>. What cannot be removed now goes
    /// with <see cref="RemoveAbandoned"/>.
    /// </summary>
    public void DeleteAll(Guid athlete)
    {
        if (settings.Backups is null)
        {
            return;
        }

        try
        {
            try
            {
                Directory.Delete(FolderOf(athlete), recursive: true);
            }
            catch (DirectoryNotFoundException)
            {
                // They never sent one.
            }

            File.Delete(MarkOf(athlete));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Backups of an account that was reset not removed yet ({Reason})", e.GetType().Name);
        }
    }

    /// <summary>
    /// Reads or changes the files of an athlete, one at a time across the pods, and gives <paramref name="gone"/> when the
    /// athlete is no more. The lock is the one an update puts on their row, which is then rolled back. A reset deletes that row
    /// in its transaction, so it waits for the work under way, and the next work waits for the reset. This is the only lock its
    /// transaction takes, so there is no deadlock. Never while a body is received.
    /// </summary>
    private static async Task<T> Locked<T>(ChalkerDbContext db, Guid athlete, T gone, Func<T> work, CancellationToken cancellation)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var found = await db.Athletes.Where(a => a.Id == athlete)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone), cancellation);
        return found == 0 ? gone : work();
    }

    /// <summary>Copies the body onto the disk, then its header before it. Stops as soon as it is over the limit, whatever length was announced, or when nothing comes any more.</summary>
    private async Task<(long Size, byte[] Sha256, DateTimeOffset ReceivedAt)> Write(string path, int format, byte[] sha256, Stream body, long limit, CancellationToken cancellation)
    {
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Delete, 0, FileOptions.Asynchronous);
        file.Position = HeaderSize;

        using var silence = new CancellationTokenSource(Timeout.InfiniteTimeSpan, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(silence.Token, cancellation);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            long size = 0;
            while (true)
            {
                // The time the disk takes is not the phone's.
                silence.CancelAfter(Silence);
                var read = await body.ReadAsync(buffer, either.Token);
                silence.CancelAfter(Timeout.InfiniteTimeSpan);
                if (read == 0)
                {
                    break;
                }

                size += read;
                if (size > limit)
                {
                    return (size, [], default);
                }

                hash.AppendData(buffer, 0, read);
                await file.WriteAsync(buffer.AsMemory(0, read), cancellation);
            }

            // To the millisecond, as the file keeps it.
            var receivedAt = DateTimeOffset.FromUnixTimeMilliseconds(time.GetUtcNow().ToUnixTimeMilliseconds());
            var header = new byte[HeaderSize];
            BinaryPrimitives.WriteInt32BigEndian(header, format);
            BinaryPrimitives.WriteInt64BigEndian(header.AsSpan(sizeof(int)), receivedAt.ToUnixTimeMilliseconds());
            sha256.CopyTo(header, sizeof(int) + sizeof(long));
            file.Position = 0;
            await file.WriteAsync(header, cancellation);
            file.Flush(flushToDisk: true);
            return (size, hash.GetHashAndReset(), receivedAt);
        }
        catch (OperationCanceledException) when (silence.IsCancellationRequested && !cancellation.IsCancellationRequested)
        {
            throw new BadHttpRequestException("The body stopped coming.", StatusCodes.Status408RequestTimeout);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Gives the file its final name, then applies the rotation: an older backup goes only once this one is stored. Refused
    /// when it no longer fits, a day having begun during the upload.
    /// </summary>
    private (Backup? Stored, int Status) Keep(Guid athlete, string partial, long size, int format, DateTimeOffset receivedAt, byte[] sha256, TimeZoneInfo zone)
    {
        var (id, room, removed) = Rotate(athlete, receivedAt, zone);
        if (size > room)
        {
            return (null, StatusCodes.Status409Conflict);
        }

        Directory.CreateDirectory(FolderOf(athlete));
        File.Move(partial, PathOf(athlete, id));
        try
        {
            removed.ForEach(old => File.Delete(PathOf(athlete, old)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The new one is safe. The next rotation removes what stayed.
            logger.LogWarning("Older backups not removed ({Reason})", e.GetType().Name);
        }

        logger.LogInformation("Backup of {Size} bytes stored, {Removed} older one(s) removed", size, removed.Count);
        return (new Backup(id, receivedAt, size, format, Convert.ToHexStringLower(sha256)), StatusCodes.Status201Created);
    }

    /// <summary>
    /// What a backup received at that time changes: its identifier, what it may take of the athlete's share, and those it
    /// makes go. Its identifier is after every other one's, even when the clock went back.
    /// </summary>
    private (Guid Id, long Room, List<Guid> Removed) Rotate(Guid athlete, DateTimeOffset receivedAt, TimeZoneInfo zone)
    {
        var files = Files(athlete);
        var now = time.GetUtcNow();
        var next = files.Count == 0 ? now : TimeOf(files[0].Id).AddMilliseconds(1);
        var id = Guid.CreateVersion7(next > now ? next : now);
        var kept = BackupRotation.Kept([(id, receivedAt), .. files.Select(f => (f.Id, f.ReceivedAt))], zone);
        return (
            id,
            Settings.MaxAthleteBytes - files.Where(f => kept.Contains(f.Id)).Sum(f => f.Size),
            files.Where(f => !kept.Contains(f.Id)).Select(f => f.Id).ToList());
    }

    /// <summary>The last received first. Under the lock: each file is opened, and none may go meanwhile.</summary>
    private List<Backup> Files(Guid athlete)
    {
        var files = new List<Backup>();
        foreach (var path in Paths(athlete))
        {
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "D", out var id))
            {
                var (backup, content) = Open(athlete, id);
                content.Dispose();
                files.Add(backup);
            }
        }

        return [.. files.OrderByDescending(f => f.Id)];
    }

    /// <summary>None only for an athlete without a folder. A volume that is absent or closed is an exception.</summary>
    private string[] Paths(Guid athlete)
    {
        try
        {
            return Directory.GetFiles(FolderOf(athlete), "*" + Complete);
        }
        catch (DirectoryNotFoundException)
        {
            CheckVolume();
            return [];
        }
    }

    /// <summary>The root of the volume is never created here: a backup would be lost with the container.</summary>
    private void CheckVolume() => Directory.GetFileSystemEntries(Settings.Path);

    /// <summary>
    /// What a stopped process left, whoever's it is: a partial file, or the mark of a reset. The backups of a reset that was
    /// committed go then. A folder without a mark is never removed: the database may have been restored from an older dump.
    /// </summary>
    private async Task RemoveAbandoned(ChalkerDbContext db, CancellationToken cancellation)
    {
        var before = time.GetUtcNow().UtcDateTime - Abandoned;
        foreach (var path in Directory.GetFiles(Settings.Path).Where(f => Path.GetExtension(f) is Partial or Reset && File.GetLastWriteTimeUtc(f) < before))
        {
            if (Path.GetExtension(path) == Reset
                && Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "D", out var athlete)
                && !await db.Athletes.AnyAsync(a => a.Id == athlete, cancellation))
            {
                DeleteAll(athlete);
            }
            else
            {
                Remove(path);
            }
        }
    }

    private void Remove(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Unfinished backup or mark not removed ({Reason})", e.GetType().Name);
        }
    }

    private (Backup Backup, Stream Content) Open(Guid athlete, Guid id)
    {
        var file = new FileStream(PathOf(athlete, id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous);
        try
        {
            var header = new byte[HeaderSize];
            file.ReadExactly(header);
            var backup = new Backup(
                id,
                DateTimeOffset.FromUnixTimeMilliseconds(BinaryPrimitives.ReadInt64BigEndian(header.AsSpan(sizeof(int)))),
                file.Length - HeaderSize,
                BinaryPrimitives.ReadInt32BigEndian(header),
                Convert.ToHexStringLower(header.AsSpan(sizeof(int) + sizeof(long))));
            return (backup, file);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    private string FolderOf(Guid athlete) => Path.Combine(Settings.Path, athlete.ToString("D"));

    private string MarkOf(Guid athlete) => FolderOf(athlete) + Reset;

    private string PathOf(Guid athlete, Guid id) => Path.Combine(FolderOf(athlete), id.ToString("D") + Complete);

    /// <summary>The first 48 bits of a UUID version 7 are its time, in milliseconds.</summary>
    private static DateTimeOffset TimeOf(Guid id) =>
        DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(id.ToString("N").AsSpan(0, 12), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
}
