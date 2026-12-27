using System.Buffers.Binary;
using System.Text;

namespace ScOWL.Databases.PostgreSql;

/// <summary>Reads the parts of a message, one after another.</summary>
internal ref struct MessageReader(ReadOnlySpan<byte> body)
{
    private ReadOnlySpan<byte> _rest = body;

    internal readonly bool IsAtEnd => _rest.IsEmpty;

    internal int ReadNumber() => BinaryPrimitives.ReadInt32BigEndian(ReadBytes(sizeof(int)));

    internal int ReadShortNumber() => BinaryPrimitives.ReadUInt16BigEndian(ReadBytes(sizeof(ushort)));

    internal string ReadText()
    {
        string text = Encoding.UTF8.GetString(_rest[.._rest.IndexOf((byte)0)]);
        _rest = _rest[(_rest.IndexOf((byte)0) + 1)..];
        return text;
    }

    internal ReadOnlySpan<byte> ReadBytes(int count)
    {
        ReadOnlySpan<byte> bytes = _rest[..count];
        _rest = _rest[count..];
        return bytes;
    }

    internal ReadOnlySpan<byte> ReadRest() => ReadBytes(_rest.Length);
}
