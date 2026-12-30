using System.Buffers.Binary;
using System.Text;

namespace ScOWL.Databases.MySql;

/// <summary>Writes the parts of one packet, in order.</summary>
internal sealed class PacketWriter
{
    private readonly MemoryStream _content = new();

    internal PacketWriter Byte(int value)
    {
        _content.WriteByte((byte)value);
        return this;
    }

    internal PacketWriter ShortNumber(int value) => Byte(value).Byte(value >> 8);

    internal PacketWriter Number(uint value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return Bytes(bytes);
    }

    internal PacketWriter LongNumber(long value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        return Bytes(bytes);
    }

    internal PacketWriter Bytes(ReadOnlySpan<byte> value)
    {
        _content.Write(value);
        return this;
    }

    /// <summary>Writes a text and the zero that ends it.</summary>
    internal PacketWriter Text(string value) => Bytes(Encoding.UTF8.GetBytes(value)).Byte(0);

    /// <summary>Writes a length and as many bytes.</summary>
    internal PacketWriter LengthAndBytes(ReadOnlySpan<byte> value)
    {
        const int LargestInOneByte = 250;
        const int EightBytes = 0xFE;
        PacketWriter start = value.Length <= LargestInOneByte ? Byte(value.Length) : Byte(EightBytes).LongNumber(value.Length);
        return start.Bytes(value);
    }

    internal byte[] ToArray() => _content.ToArray();
}
