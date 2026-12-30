using System.Buffers.Binary;
using System.Text;

namespace ScOWL.Databases.Firebird;

/// <summary>Puts a message together. Every part of it starts at a multiple of four bytes.</summary>
internal sealed class WireWriter
{
    private const int Step = 4;

    private readonly MemoryStream _content = new();

    internal WireWriter Number(int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        _content.Write(bytes);
        return this;
    }

    internal WireWriter LongNumber(long value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(bytes, value);
        _content.Write(bytes);
        return this;
    }

    /// <summary>Writes bytes after their length.</summary>
    internal WireWriter Bytes(ReadOnlySpan<byte> bytes) => Number(bytes.Length).Fixed(bytes);

    internal WireWriter Text(string text) => Bytes(Encoding.UTF8.GetBytes(text));

    /// <summary>Writes bytes without their length, which the server knows.</summary>
    internal WireWriter Fixed(ReadOnlySpan<byte> bytes)
    {
        _content.Write(bytes);
        _content.Write(stackalloc byte[PaddingOf(bytes.Length)]);
        return this;
    }

    internal byte[] ToArray() => _content.ToArray();

    internal static int PaddingOf(int length) => (Step - (length % Step)) % Step;
}
