using System.Buffers.Binary;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

/// <summary>Sends messages and reads the answers, encrypted once both sides have a key.</summary>
internal sealed class WireStream(Stream stream) : IDisposable
{
    // No text or value of Firebird is longer. A length above it can only come from something else than Firebird.
    private const int LongestPart = 1 << 24;

    private readonly Lock _outgoing = new();
    private readonly BufferedStream _incoming = new(stream, 65_536);
    private ChaChaCipher? _sending;
    private ChaChaCipher? _receiving;

    /// <summary>Gets whether the connection broke. Nothing more can be sent then.</summary>
    internal bool IsLost { get; private set; }

    internal void Encrypt(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce)
    {
        _sending = new ChaChaCipher(key, nonce);
        _receiving = new ChaChaCipher(key, nonce);
    }

    /// <summary>Sends a message. Another thread may send one meanwhile, to stop a question.</summary>
    internal void Send(WireWriter message)
    {
        byte[] content = message.ToArray();
        lock (_outgoing)
        {
            _sending?.Apply(content);
            try
            {
                stream.Write(content);
                stream.Flush();
            }
            catch (IOException exception)
            {
                throw Lose(exception);
            }
        }
    }

    internal int ReadNumber() => BinaryPrimitives.ReadInt32BigEndian(ReadFixed(sizeof(int)));

    internal long ReadLongNumber() => BinaryPrimitives.ReadInt64BigEndian(ReadFixed(sizeof(long)));

    /// <summary>Reads bytes that follow their length.</summary>
    internal byte[] ReadBytes()
    {
        int length = ReadNumber();
        return length is >= 0 and <= LongestPart ? ReadFixed(length) : throw NotUnderstood();
    }

    /// <summary>Reads bytes of a known length, and skips what fills them up.</summary>
    internal byte[] ReadFixed(int length)
    {
        byte[] content = new byte[length + WireWriter.PaddingOf(length)];
        try
        {
            _incoming.ReadExactly(content);
        }
        catch (IOException exception)
        {
            throw Lose(exception);
        }

        _receiving?.Apply(content);
        return content.Length == length ? content : content[..length];
    }

    /// <summary>Makes the error for an answer that Firebird would not give. Nobody knows where the next one starts.</summary>
    internal DatabaseException NotUnderstood()
    {
        IsLost = true;
        return new DatabaseException("The server does not answer as Firebird 4 or later does.");
    }

    public void Dispose()
    {
        _incoming.Dispose();
        stream.Dispose();
    }

    private DatabaseException Lose(IOException exception)
    {
        IsLost = true;
        return new DatabaseException("The connection to Firebird was lost, or the server took too long to answer.", exception);
    }
}
