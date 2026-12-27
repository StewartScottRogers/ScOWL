using System.Buffers.Binary;
using System.Text;

namespace ScOWL.Databases.PostgreSql;

/// <summary>One message of PostgreSQL's network protocol, version 3.</summary>
/// <param name="Type">The letter that says what it is.</param>
/// <param name="Body">What follows the letter and the length.</param>
internal readonly record struct Message(char Type, byte[] Body)
{
    internal const int LengthOfLength = 4;

    /// <summary>Writes a message, or one without a letter when it is the first of a connection.</summary>
    internal static byte[] Write(char? type, params ReadOnlySpan<byte[]> parts)
    {
        int length = LengthOfLength;
        foreach (byte[] part in parts)
        {
            length += part.Length;
        }

        using MemoryStream message = new(length + 1);
        if (type is not null)
        {
            message.WriteByte((byte)type.Value);
        }

        message.Write(Number(length));
        foreach (byte[] part in parts)
        {
            message.Write(part);
        }

        return message.ToArray();
    }

    /// <summary>Writes a text that ends with a zero byte.</summary>
    /// <exception cref="ArgumentException">The text has a zero of its own. The rest of it would be read as another part of the message.</exception>
    internal static byte[] Text(string text) => text.Contains('\0')
        ? throw new ArgumentException("The text has a zero character in it.", nameof(text))
        : [.. Encoding.UTF8.GetBytes(text), 0];

    internal static byte[] Number(int number)
    {
        byte[] bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, number);
        return bytes;
    }

    internal static byte[] ShortNumber(int number)
    {
        byte[] bytes = new byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, checked((ushort)number));
        return bytes;
    }

    /// <summary>Starts reading the body.</summary>
    internal MessageReader Read() => new(Body);
}
