using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;

namespace ZenGear.Services.Audit.ActivityLog;

/// <summary>
/// The position after the last event of a page: its <c>occurred_at</c> and id, the sort key of the search, as an opaque
/// base64url string (DEC-134 (2)).
/// </summary>
public readonly record struct ActivityCursor(DateTimeOffset OccurredAt, Guid Id)
{
    private const int Length = sizeof(long) + 16;

    public string Encode()
    {
        Span<byte> bytes = stackalloc byte[Length];
        BinaryPrimitives.WriteInt64BigEndian(bytes, OccurredAt.UtcTicks);
        Id.TryWriteBytes(bytes[sizeof(long)..], bigEndian: true, out _);
        return Base64Url.EncodeToString(bytes);
    }

    /// <summary>False for a string <see cref="Encode"/> did not produce.</summary>
    public static bool TryParse(string? value, out ActivityCursor cursor)
    {
        cursor = default;
        Span<byte> bytes = stackalloc byte[Length + 2];
        // DecodeFromChars reports bad input by its status; TryDecodeFromChars throws a FormatException on it.
        if (string.IsNullOrEmpty(value)
            || Base64Url.DecodeFromChars(value, bytes, out var consumed, out var written) != OperationStatus.Done
            || consumed != value.Length
            || written != Length)
        {
            return false;
        }

        var ticks = BinaryPrimitives.ReadInt64BigEndian(bytes);
        if (ticks < DateTimeOffset.MinValue.UtcTicks || ticks > DateTimeOffset.MaxValue.UtcTicks)
        {
            return false;
        }

        cursor = new ActivityCursor(new DateTimeOffset(ticks, TimeSpan.Zero), new Guid(bytes[sizeof(long)..Length], bigEndian: true));
        return true;
    }
}
