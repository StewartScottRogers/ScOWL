using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

/// <summary>Sends and receives packets: a length of three bytes, a number that counts them, and the content.</summary>
internal sealed class PacketStream(Stream stream) : IDisposable
{
    private const int HeaderLength = 4;
    private const int LongestPart = 0xFFFFFF;

    // MySQL itself never sends more than this.
    private const int LongestPacket = 1 << 30;

    private Stream _stream = stream;

    // Only for reading. Packets are written whole, straight to the stream.
    private BufferedStream _incoming = new(stream, 65_536);
    private byte _number;

    /// <summary>Gets whether the connection broke. Nothing more can be sent then.</summary>
    internal bool IsLost { get; private set; }

    /// <summary>Goes on over another stream. What the old one still held was sent by somebody who cannot encrypt.</summary>
    internal void SwitchTo(Func<Stream, Stream> change)
    {
        _stream = change(_stream);
        _incoming = new BufferedStream(_stream, 65_536);
    }

    /// <summary>Sends a command, which starts to count from 0 again.</summary>
    internal void SendCommand(byte[] content)
    {
        _number = 0;
        Send(content);
    }

    /// <summary>Sends the next packet. One that is too long goes in parts, and a shorter part ends it.</summary>
    internal void Send(byte[] content)
    {
        using MemoryStream all = new();
        int start = 0;
        int length;
        do
        {
            length = Math.Min(content.Length - start, LongestPart);
            all.Write([(byte)length, (byte)(length >> 8), (byte)(length >> 16), _number++]);
            all.Write(content, start, length);
            start += length;
        }
        while (length == LongestPart);

        try
        {
            _stream.Write(all.GetBuffer(), 0, (int)all.Length);
            _stream.Flush();
        }
        catch (IOException exception)
        {
            throw Lose(exception);
        }
    }

    internal byte[] Receive()
    {
        try
        {
            byte[] content = ReceivePart(out bool isLast);
            while (!isLast)
            {
                content = [.. content, .. ReceivePart(out isLast)];
                if (content.Length > LongestPacket)
                {
                    IsLost = true;
                    throw new DatabaseException("The server does not answer as MySQL does.");
                }
            }

            return content;
        }
        catch (IOException exception)
        {
            throw Lose(exception);
        }
    }

    public void Dispose()
    {
        _incoming.Dispose();
        _stream.Dispose();
    }

    private byte[] ReceivePart(out bool isLast)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        _incoming.ReadExactly(header);
        int length = header[0] | (header[1] << 8) | (header[2] << 16);
        _number = (byte)(header[3] + 1);
        byte[] part = new byte[length];
        _incoming.ReadExactly(part);
        isLast = length < LongestPart;
        return part;
    }

    private DatabaseException Lose(IOException exception)
    {
        IsLost = true;
        return new DatabaseException("The connection to MySQL was lost, or the server took too long to answer.", exception);
    }
}
