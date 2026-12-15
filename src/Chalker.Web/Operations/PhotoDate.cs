namespace Chalker.Web.Operations;

/// <summary>The date a JPEG was taken, from its EXIF <c>DateTimeOriginal</c> (ADR 0041). Nothing else is read.</summary>
internal static class PhotoDate
{
    /// <summary>The local date and time written by the camera, or null for any other format, a missing tag or a malformed file.</summary>
    public static DateTime? TakenAt(byte[] jpeg)
    {
        try
        {
            return Read(jpeg);
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    private static DateTime? Read(byte[] b)
    {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8)
        {
            return null;
        }

        var at = 2;
        while (at + 4 <= b.Length && b[at] == 0xFF)
        {
            var marker = b[at + 1];
            if (marker is 0xDA or 0xD9)
            {
                return null;
            }

            var length = (b[at + 2] << 8) | b[at + 3];
            if (marker == 0xE1 && length >= 8 && b.AsSpan(at + 4, 6).SequenceEqual("Exif\0\0"u8))
            {
                return Tiff(b, at + 10, Math.Min(b.Length, at + 2 + length));
            }

            at += 2 + length;
        }

        return null;
    }

    private static DateTime? Tiff(byte[] b, int start, int end)
    {
        var little = b[start] == 'I';
        ushort U16(int o) => little ? (ushort)(b[o] | (b[o + 1] << 8)) : (ushort)((b[o] << 8) | b[o + 1]);
        uint U32(int o) => little
            ? (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24))
            : (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);

        DateTime? Directory(uint offset, bool main)
        {
            var o = start + (int)offset;
            if (o + 2 > end)
            {
                return null;
            }

            var count = U16(o);
            for (var i = 0; i < count && o + 2 + ((i + 1) * 12) <= end; i++)
            {
                var entry = o + 2 + (i * 12);
                var tag = U16(entry);
                if (main && tag == 0x8769 && Directory(U32(entry + 8), false) is { } found)
                {
                    return found;
                }

                if (!main && tag == 0x9003 && U32(entry + 4) >= 19)
                {
                    var text = System.Text.Encoding.ASCII.GetString(b, start + (int)U32(entry + 8), 19);
                    return DateTime.TryParseExact(text, "yyyy:MM:dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var taken) ? taken : null;
                }
            }

            return null;
        }

        return Directory(U32(start + 4), true);
    }
}
