using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using Chalker.Domain;

namespace Chalker.Web.Operations;

/// <summary>All the server knows of a backup, besides its athlete.</summary>
internal sealed record Backup(Guid Id, DateTimeOffset ReceivedAt, long Size, int Format, string Sha256);

/// <summary>
/// The encrypted backups of the phones (#1092, ADR 0066), one file each on a volume of their own:
/// <c>{athlete}/{backup}.backup</c>, named from identifiers of the server only. The file starts with its format version (4 bytes)
/// and its SHA-256 (32 bytes), then holds the bytes received, which the server cannot read. Its date is in its identifier, a
/// UUID version 7. A file has its final name once it is complete, checked and on the disk, and is never changed after.
/// </summary>
internal sealed class BackupStore(ChalkerSettings settings, TimeProvider time, ILogger<BackupStore> logger)
{
    private const int HeaderSize = sizeof(int) + SHA256.HashSizeInBytes;
    private const string Complete = ".backup";
    private const string Partial = ".partial";

    /// <summary>What a stopped process left behind: far longer than any upload lasts.</summary>
    private static readonly TimeSpan PartialLifetime = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<Guid, byte> _receiving = new();

    /// <summary>One change of the kept files at a time, so that a deletion and a rotation never remove both backups of a day.</summary>
    private readonly Lock _changes = new();

    private BackupSettings Settings => settings.Backups ?? throw new InvalidOperationException("Backups are not configured.");

    /// <summary>
    /// Reads a backup to the end, then stores it and removes those the rotation no longer keeps. Null with the status that
    /// says why when it is refused: whatever was there before is then untouched.
    /// </summary>
    public async Task<(Backup? Stored, int Status)> Receive(Guid athlete, int format, byte[] sha256, Stream body, TimeZoneInfo zone, CancellationToken cancellation)
    {
        var directory = DirectoryOf(athlete);
        var partial = Path.Combine(directory, Guid.CreateVersion7(time.GetUtcNow()) + Partial);

        // One at a time: uploads under way would otherwise take more of the volume than an athlete's share.
        if (!_receiving.TryAdd(athlete, 0))
        {
            return (null, StatusCodes.Status429TooManyRequests);
        }

        try
        {
            Directory.CreateDirectory(directory);
            RemoveAbandoned(directory);
            var limit = Math.Min(Settings.MaxBytes, Room(directory, time.GetUtcNow(), zone));
            if (limit <= 0)
            {
                return (null, StatusCodes.Status409Conflict);
            }

            var (size, actual) = await Write(partial, format, sha256, body, limit, cancellation);
            if (size > limit)
            {
                return (null, limit == Settings.MaxBytes ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status409Conflict);
            }

            if (size == 0 || !actual.AsSpan().SequenceEqual(sha256))
            {
                return (null, StatusCodes.Status422UnprocessableEntity);
            }

            return Keep(directory, partial, size, format, sha256, zone) is { } stored
                ? (stored, StatusCodes.Status201Created)
                : (null, StatusCodes.Status409Conflict);
        }
        finally
        {
            Remove(partial);
            _receiving.TryRemove(athlete, out _);
        }
    }

    /// <summary>The athlete's backups, the newest first.</summary>
    public async Task<IReadOnlyList<Backup>> List(Guid athlete, CancellationToken cancellation)
    {
        var backups = new List<Backup>();
        foreach (var file in Files(DirectoryOf(athlete)).OrderByDescending(f => f.Id))
        {
            if (await Open(athlete, file.Id, cancellation) is var (backup, content))
            {
                await content.DisposeAsync();
                backups.Add(backup);
            }
        }

        return backups;
    }

    /// <summary>One backup of the athlete, its content ready to be read; null when they have none of this identifier.</summary>
    public async Task<(Backup Backup, Stream Content)?> Open(Guid athlete, Guid id, CancellationToken cancellation)
    {
        FileStream file;
        try
        {
            file = new FileStream(PathOf(DirectoryOf(athlete), id), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }

        try
        {
            var header = new byte[HeaderSize];
            await file.ReadExactlyAsync(header, cancellation);
            return (Describe(id, file.Length - HeaderSize, BinaryPrimitives.ReadInt32BigEndian(header), header.AsSpan(sizeof(int))), file);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    /// <summary>False when the athlete has no backup of this identifier.</summary>
    public bool Delete(Guid athlete, Guid id)
    {
        lock (_changes)
        {
            var path = PathOf(DirectoryOf(athlete), id);
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
    }

    /// <summary>Everything of an athlete who resets their account (#554), an upload under way included. Nothing without the setting.</summary>
    public void DeleteAll(Guid athlete)
    {
        if (settings.Backups is null)
        {
            return;
        }

        lock (_changes)
        {
            var directory = DirectoryOf(athlete);
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(directory).Where(f => Path.GetExtension(f) is Complete or Partial))
            {
                File.Delete(file);
            }

            try
            {
                Directory.Delete(directory);
            }
            catch (IOException)
            {
                // A file deleted while it is read or written stays on NFS, under another name, until it is closed.
            }
        }
    }

    /// <summary>Copies the body behind its header and onto the disk. Stops as soon as it is over the limit, whatever length was announced.</summary>
    private static async Task<(long Size, byte[] Sha256)> Write(string path, int format, byte[] sha256, Stream body, long limit, CancellationToken cancellation)
    {
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Delete, 0, FileOptions.Asynchronous);
        var header = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header, format);
        sha256.CopyTo(header, sizeof(int));
        await file.WriteAsync(header, cancellation);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            long size = 0;
            int read;
            while ((read = await body.ReadAsync(buffer, cancellation)) > 0)
            {
                size += read;
                if (size > limit)
                {
                    return (size, []);
                }

                hash.AppendData(buffer, 0, read);
                await file.WriteAsync(buffer.AsMemory(0, read), cancellation);
            }

            file.Flush(flushToDisk: true);
            return (size, hash.GetHashAndReset());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Gives the file its final name, then applies the rotation: an older backup goes only once this one is stored. Null
    /// when it no longer fits, a day having begun during the upload.
    /// </summary>
    private Backup? Keep(string directory, string partial, long size, int format, byte[] sha256, TimeZoneInfo zone)
    {
        lock (_changes)
        {
            var now = time.GetUtcNow();
            if (size > Room(directory, now, zone))
            {
                return null;
            }

            var id = Guid.CreateVersion7(now);
            var older = Files(directory);
            File.Move(partial, PathOf(directory, id));

            var kept = BackupRotation.Kept([(id, now), .. older.Select(f => (f.Id, ReceivedAt(f.Id)))], zone);
            var removed = 0;
            try
            {
                foreach (var file in older.Where(f => !kept.Contains(f.Id)))
                {
                    File.Delete(PathOf(directory, file.Id));
                    removed++;
                }
            }
            catch (IOException e)
            {
                // The new one is safe. The next rotation removes what stayed.
                logger.LogWarning("Older backups not removed ({Reason})", e.GetType().Name);
            }

            logger.LogInformation("Backup of {Size} bytes stored, {Removed} older one(s) removed", size, removed);
            return Describe(id, size, format, sha256);
        }
    }

    /// <summary>What is left of the athlete's share, once the rotation has made room for a backup received now.</summary>
    private long Room(string directory, DateTimeOffset now, TimeZoneInfo zone)
    {
        var files = Files(directory);
        var kept = BackupRotation.Kept([(Guid.CreateVersion7(now), now), .. files.Select(f => (f.Id, ReceivedAt(f.Id)))], zone);
        return Settings.MaxAthleteBytes - files.Where(f => kept.Contains(f.Id)).Sum(f => f.Size);
    }

    private static List<(Guid Id, long Size)> Files(string directory)
    {
        var files = new List<(Guid, long)>();
        foreach (var file in new DirectoryInfo(directory) is { Exists: true } found ? found.GetFiles("*" + Complete) : [])
        {
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name), "D", out var id) && file.Exists)
            {
                files.Add((id, file.Length - HeaderSize));
            }
        }

        return files;
    }

    private void RemoveAbandoned(string directory)
    {
        foreach (var file in Directory.GetFiles(directory, "*" + Partial))
        {
            if (File.GetLastWriteTimeUtc(file) < time.GetUtcNow().UtcDateTime - PartialLifetime)
            {
                File.Delete(file);
            }
        }
    }

    /// <summary>Nothing left to remove is the usual case: the file has its final name, or its athlete is gone.</summary>
    private void Remove(string partial)
    {
        try
        {
            if (File.Exists(partial))
            {
                File.Delete(partial);
            }
        }
        catch (IOException e)
        {
            logger.LogWarning("Unfinished backup not removed ({Reason})", e.GetType().Name);
        }
    }

    /// <summary>
    /// The folder of an athlete. The folder above is the volume and is never created here: without it, an athlete would seem
    /// to have no backup, and a new one would be lost with the container. The answer is then 503.
    /// </summary>
    private string DirectoryOf(Guid athlete) =>
        Directory.Exists(Settings.Path) ? Path.Combine(Settings.Path, athlete.ToString("D")) : throw new IOException("The volume of the backups is not there.");

    private static string PathOf(string directory, Guid id) => Path.Combine(directory, id.ToString("D") + Complete);

    private static Backup Describe(Guid id, long size, int format, ReadOnlySpan<byte> sha256) =>
        new(id, ReceivedAt(id), size, format, Convert.ToHexStringLower(sha256));

    /// <summary>The first 48 bits of a UUID version 7 are its time, in milliseconds.</summary>
    private static DateTimeOffset ReceivedAt(Guid id) =>
        DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(id.ToString("N").AsSpan(0, 12), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
}
