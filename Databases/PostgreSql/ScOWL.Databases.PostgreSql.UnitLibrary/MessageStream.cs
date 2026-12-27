using System.Buffers.Binary;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>Sends and receives messages.</summary>
internal sealed class MessageStream(Stream stream) : IDisposable
{
    // PostgreSQL itself never sends more than this.
    private const int LongestMessage = 1 << 30;

    // Only for reading. Messages are written whole, straight to the stream.
    private readonly BufferedStream _incoming = new(stream, 65_536);

    /// <summary>Gets whether the connection broke. Nothing more can be sent then.</summary>
    internal bool IsLost { get; private set; }

    internal void Send(params ReadOnlySpan<byte[]> messages)
    {
        using MemoryStream all = new();
        foreach (byte[] message in messages)
        {
            all.Write(message);
        }

        try
        {
            stream.Write(all.GetBuffer(), 0, (int)all.Length);
            stream.Flush();
        }
        catch (IOException exception)
        {
            throw Lose(exception);
        }
    }

    internal Message Receive()
    {
        try
        {
            Span<byte> start = stackalloc byte[1 + Message.LengthOfLength];
            _incoming.ReadExactly(start);
            int length = BinaryPrimitives.ReadInt32BigEndian(start[1..]) - Message.LengthOfLength;
            if (length is < 0 or > LongestMessage)
            {
                IsLost = true;
                throw new DatabaseException("The server does not answer as PostgreSQL does.");
            }

            byte[] body = new byte[length];
            _incoming.ReadExactly(body);
            return new Message((char)start[0], body);
        }
        catch (IOException exception)
        {
            throw Lose(exception);
        }
    }

    public void Dispose()
    {
        _incoming.Dispose();
        stream.Dispose();
    }

    private DatabaseException Lose(IOException exception)
    {
        IsLost = true;
        return new DatabaseException("The connection to PostgreSQL was lost, or the server took too long to answer.", exception);
    }
}
