using System.Buffers.Binary;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

/// <summary>Reads the parts of one packet, in order.</summary>
internal sealed class PacketReader(byte[] packet)
{
    private int _position;

    internal bool IsAtEnd => _position >= packet.Length;

    internal ReadOnlySpan<byte> ReadBytes(int count)
    {
        if (count < 0 || count > packet.Length - _position)
        {
            throw new DatabaseException("The server does not answer as MySQL does.");
        }

        ReadOnlySpan<byte> bytes = packet.AsSpan(_position, count);
        _position += count;
        return bytes;
    }

    internal ReadOnlySpan<byte> ReadRest() => ReadBytes(packet.Length - _position);

    internal byte ReadByte() => ReadBytes(1)[0];

    internal ushort ReadShortNumber() => BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(sizeof(ushort)));

    internal uint ReadNumber() => BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(sizeof(uint)));

    internal long ReadLongNumber() => BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(sizeof(long)));

    internal double ReadDouble() => BinaryPrimitives.ReadDoubleLittleEndian(ReadBytes(sizeof(double)));

    internal float ReadFloat() => BinaryPrimitives.ReadSingleLittleEndian(ReadBytes(sizeof(float)));

    /// <summary>Reads a length, which takes one byte when it is small and up to nine when it is not.</summary>
    internal int ReadLength()
    {
        const int TwoBytes = 0xFC;
        const int ThreeBytes = 0xFD;
        const int EightBytes = 0xFE;
        long length = ReadByte() switch
        {
            TwoBytes => ReadShortNumber(),
            ThreeBytes => ReadShortNumber() | (ReadByte() << 16),
            EightBytes => ReadLongNumber(),
            byte small => small,
        };
        return length is >= 0 and <= int.MaxValue ? (int)length : throw new DatabaseException("The server does not answer as MySQL does.");
    }

    internal ReadOnlySpan<byte> ReadLengthAndBytes() => ReadBytes(ReadLength());

    /// <summary>Reads a text that a zero ends, or the end of the packet.</summary>
    internal string ReadText()
    {
        ReadOnlySpan<byte> rest = packet.AsSpan(_position);
        int length = rest.IndexOf((byte)0);
        length = length < 0 ? rest.Length : length;
        string text = Encoding.UTF8.GetString(rest[..length]);
        _position = Math.Min(packet.Length, _position + length + 1);
        return text;
    }
}
