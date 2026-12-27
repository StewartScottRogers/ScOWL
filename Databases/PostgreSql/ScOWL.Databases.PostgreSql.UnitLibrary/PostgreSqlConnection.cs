using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>An open connection, over PostgreSQL's own network protocol. Use it from one thread at a time.</summary>
internal sealed class PostgreSqlConnection : IDisposable
{
    private const int ProtocolVersion = 3 << 16;
    private const int EncryptionRequest = 80_877_103;
    private const int SecondsToConnect = 15;

    // The server sends this many rows and then waits, so a question that stops early leaves few rows to throw away.
    private const int RowsAtOnce = 500;

    private readonly MessageStream _messages;
    private bool _isBusy;

    private PostgreSqlConnection(MessageStream messages) => _messages = messages;

    internal static PostgreSqlConnection Open(ConnectionSettings settings, bool isReadOnly)
    {
        Socket socket = Connect(settings);
        try
        {
            socket.ReceiveTimeout = SecondsToConnect * 1_000;
            (Stream stream, bool isEncrypted) = Encrypt(new NetworkStream(socket, ownsSocket: true), settings);
            PostgreSqlConnection connection = new(new MessageStream(stream));

            bool isThisComputer = IPAddress.IsLoopback(((IPEndPoint)socket.RemoteEndPoint!).Address);
            bool isServerKnown = isThisComputer || (isEncrypted && settings.Encryption == Encryption.VerifyFull);
            connection.SignIn(settings, isReadOnly, isServerKnown);

            // From here on, a slow answer is only a slow question.
            socket.ReceiveTimeout = 0;
            return connection;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Runs a statement and hands over its rows one at a time.</summary>
    internal IEnumerable<object?[]> Query(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_isBusy)
        {
            throw new InvalidOperationException("The rows of the last question are still being read.");
        }

        _isBusy = true;
        try
        {
            _messages.Send(
                Message.Write('P', Message.Text(string.Empty), Message.Text(sql), Message.ShortNumber(0)),
                WriteBind(parameters),
                Message.Write('D', "P"u8.ToArray(), Message.Text(string.Empty)),
                AskForRows(),
                Message.Write('H'));
            int[] types = [];
            for (Message message = ReceiveOrThrow(); message.Type is not ('C' or 'I'); message = ReceiveOrThrow())
            {
                switch (message.Type)
                {
                    case 'T':
                        types = ReadTypes(message);
                        break;
                    case 'D':
                        yield return ReadRow(message, types);
                        cancellationToken.ThrowIfCancellationRequested();
                        break;
                    case 's':
                        _messages.Send(AskForRows(), Message.Write('H'));
                        break;
                    default:
                        break;
                }
            }
        }
        finally
        {
            Finish();
            _isBusy = false;
        }
    }

    public void Dispose()
    {
        if (!_messages.IsLost)
        {
            try
            {
                _messages.Send(Message.Write('X'));
            }
            catch (DatabaseException)
            {
                // The server has gone already, and saying goodbye is only polite.
            }
        }

        _messages.Dispose();
    }

    private static Socket Connect(ConnectionSettings settings)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(SecondsToConnect));
        try
        {
            Socket socket = ConnectToFirstAsync(settings, timeout.Token).GetAwaiter().GetResult();
            socket.NoDelay = true;
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            return socket;
        }
        catch (SocketException exception)
        {
            // The exception's own message can name the server. This one says only what went wrong.
            throw new DatabaseException($"Cannot reach the PostgreSQL server: {new SocketException(exception.ErrorCode).Message}");
        }
        catch (OperationCanceledException)
        {
            throw new DatabaseException($"The PostgreSQL server did not answer within {SecondsToConnect} seconds.");
        }
    }

    // Tries every address at once. One after another, "localhost" takes Windows two seconds when only its second address answers.
    private static async Task<Socket> ConnectToFirstAsync(ConnectionSettings settings, CancellationToken cancellationToken)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(settings.Host, cancellationToken).ConfigureAwait(false);
        using CancellationTokenSource others = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        List<Task<Socket>> attempts = [.. addresses.Select(address => ConnectToAsync(address, settings.Port, others.Token))];
        while (attempts.Count > 1)
        {
            Task<Socket> finished = await Task.WhenAny(attempts).ConfigureAwait(false);
            attempts.Remove(finished);
            if (finished.IsCompletedSuccessfully)
            {
                await others.CancelAsync().ConfigureAwait(false);
                await CloseAsync(attempts).ConfigureAwait(false);
                return await finished.ConfigureAwait(false);
            }
        }

        return await attempts.Single().ConfigureAwait(false);
    }

    private static async Task<Socket> ConnectToAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken).ConfigureAwait(false);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    // An attempt can succeed just before it is cancelled.
    private static async Task CloseAsync(IEnumerable<Task<Socket>> attempts)
    {
        foreach (Task<Socket> attempt in attempts)
        {
            try
            {
                (await attempt.ConfigureAwait(false)).Dispose();
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                // It did not connect, so there is nothing to close.
            }
        }
    }

    private static (Stream Stream, bool IsEncrypted) Encrypt(NetworkStream stream, ConnectionSettings settings)
    {
        if (settings.Encryption == Encryption.Disable)
        {
            return (stream, false);
        }

        int answer;
        try
        {
            // One byte, straight from the network. Anything after it was sent by somebody who cannot encrypt.
            stream.Write(Message.Write(null, Message.Number(EncryptionRequest)));
            answer = stream.ReadByte();
        }
        catch (IOException exception)
        {
            throw new DatabaseException("The PostgreSQL server did not answer.", exception);
        }

        if (answer != 'S')
        {
            return answer == 'N' && settings.Encryption == Encryption.Prefer
                ? (stream, false)
                : throw new DatabaseException("The server does not encrypt connections, and SslMode asks for it.");
        }

        bool mustBeValid = settings.Encryption == Encryption.VerifyFull;
        SslStream encrypted = new(stream, leaveInnerStreamOpen: false, (_, _, _, errors) => !mustBeValid || errors == SslPolicyErrors.None);
        try
        {
            encrypted.AuthenticateAsClient(settings.Host);
            return (encrypted, true);
        }
        catch (Exception exception) when (exception is AuthenticationException or IOException)
        {
            encrypted.Dispose();
            throw new DatabaseException(
                mustBeValid
                    ? "The server's certificate is not valid for this server, or not from an authority that this computer trusts."
                    : "The server and this computer could not agree on how to encrypt.",
                exception);
        }
    }

    private void SignIn(ConnectionSettings settings, bool isReadOnly, bool isServerKnown)
    {
        _messages.Send(WriteStart(settings, isReadOnly));
        ScramSignIn? scram = null;
        bool isAccepted = false;
        for (Message message = ReceiveOrThrow(); message.Type != 'Z'; message = ReceiveOrThrow())
        {
            if (message.Type != 'R')
            {
                continue;
            }

            MessageReader reader = message.Read();
            switch (reader.ReadNumber())
            {
                case 0:
                    // A server that skips its own proof may not know the password at all.
                    isAccepted = scram is null or { IsServerProved: true };
                    break;
                case 3 when isServerKnown:
                    SendPassword(Message.Text(PasswordOf(settings)));
                    break;
                case 3:
                    throw new DatabaseException("The server asks for the password itself, and ScOWL cannot be sure who would read it. Use SslMode=verify-full, or let the server use SCRAM-SHA-256.");
                case 5:
                    SendPassword(Message.Text(HashWithMd5(settings.User, PasswordOf(settings), reader.ReadBytes(4))));
                    break;
                case 10:
                    scram = StartScram(reader, PasswordOf(settings));
                    break;
                case 11 when scram is not null:
                    SendPassword(Encoding.UTF8.GetBytes(scram.Answer(Encoding.UTF8.GetString(reader.ReadRest()))));
                    break;
                case 12 when scram is not null:
                    scram.CheckServer(Encoding.UTF8.GetString(reader.ReadRest()));
                    break;
                default:
                    throw new DatabaseException("The server asks for a kind of sign-in that ScOWL does not support. It supports SCRAM-SHA-256, MD5 and plain passwords.");
            }
        }

        if (!isAccepted)
        {
            throw new DatabaseException("The server did not finish the sign-in.");
        }
    }

    // With these settings, values always arrive in the forms that ColumnValues reads.
    private static byte[] WriteStart(ConnectionSettings settings, bool isReadOnly)
    {
        (string Name, string Value)[] parameters =
        [
            ("user", settings.User),
            ("database", settings.Database),
            ("application_name", "ScOWL"),
            ("client_encoding", "UTF8"),
            ("DateStyle", "ISO"),
            ("TimeZone", "UTC"),
            ("bytea_output", "hex"),
            ("lc_monetary", "C"),
            ("extra_float_digits", "3"),
            ("default_transaction_read_only", isReadOnly ? "on" : "off"),
        ];
        byte[] pairs = [.. parameters.SelectMany(pair => Message.Text(pair.Name).Concat(Message.Text(pair.Value))), 0];
        return Message.Write(null, Message.Number(ProtocolVersion), pairs);
    }

    private ScramSignIn StartScram(MessageReader mechanisms, string password)
    {
        bool isOffered = false;
        while (!mechanisms.IsAtEnd)
        {
            isOffered |= mechanisms.ReadText() == ScramSignIn.Name;
        }

        if (!isOffered)
        {
            throw new DatabaseException($"The server does not offer {ScramSignIn.Name}.");
        }

        ScramSignIn scram = ScramSignIn.Create(password);
        byte[] first = Encoding.UTF8.GetBytes(scram.FirstMessage);
        SendPassword([.. Message.Text(ScramSignIn.Name), .. Message.Number(first.Length), .. first]);
        return scram;
    }

    private void SendPassword(byte[] body) => _messages.Send(Message.Write('p', body));

    private static string PasswordOf(ConnectionSettings settings) =>
        settings.Password ?? throw new DatabaseException("The server asks for a password, and the connection information has none.");

    // PostgreSQL asks for this only when it is set up to. It is old and weak, but it hides the password.
    private static string HashWithMd5(string user, string password, ReadOnlySpan<byte> salt)
    {
        string inner = Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(password + user)));
        return "md5" + Convert.ToHexStringLower(MD5.HashData([.. Encoding.UTF8.GetBytes(inner), .. salt]));
    }

    private static byte[] AskForRows() => Message.Write('E', Message.Text(string.Empty), Message.Number(RowsAtOnce));

    private static byte[] WriteBind(IReadOnlyList<object> parameters)
    {
        byte[] values =
        [
            .. parameters
                .Select(value => Encoding.UTF8.GetBytes(WriteValue(value)))
                .SelectMany(bytes => Message.Number(bytes.Length).Concat(bytes)),
        ];
        byte[] none = Message.ShortNumber(0);
        return Message.Write('B', Message.Text(string.Empty), Message.Text(string.Empty), none, Message.ShortNumber(parameters.Count), values, none);
    }

    private static string WriteValue(object value) => value switch
    {
        string text => text,
        bool truth => truth ? "true" : "false",
        long or decimal or double => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
        _ => throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database."),
    };

    private static int[] ReadTypes(Message message)
    {
        const int BytesBeforeType = 6;
        const int BytesAfterType = 8;
        MessageReader reader = message.Read();
        int[] types = new int[reader.ReadShortNumber()];
        for (int column = 0; column < types.Length; column++)
        {
            _ = reader.ReadText();
            _ = reader.ReadBytes(BytesBeforeType);
            types[column] = reader.ReadNumber();
            _ = reader.ReadBytes(BytesAfterType);
        }

        return types;
    }

    private static object?[] ReadRow(Message message, int[] types)
    {
        MessageReader reader = message.Read();
        object?[] row = new object?[reader.ReadShortNumber()];
        for (int column = 0; column < row.Length; column++)
        {
            // A length of -1 means NULL.
            int length = reader.ReadNumber();
            row[column] = length < 0 ? null : ColumnValues.Read(types[column], Encoding.UTF8.GetString(reader.ReadBytes(length)));
        }

        return row;
    }

    private Message ReceiveOrThrow()
    {
        Message message = _messages.Receive();
        return message.Type == 'E' ? throw ReadError(message) : message;
    }

    private static DatabaseException ReadError(Message message)
    {
        MessageReader reader = message.Read();
        string text = "PostgreSQL failed and gave no reason.";
        for (char field = (char)reader.ReadBytes(1)[0]; field != '\0'; field = (char)reader.ReadBytes(1)[0])
        {
            string value = reader.ReadText();
            text = field == 'M' ? value : text;
        }

        return new DatabaseException(text);
    }

    // Ends the question on the server, whether or not all of its rows were read, and throws away what is still on its way.
    private void Finish()
    {
        if (_messages.IsLost)
        {
            return;
        }

        try
        {
            _messages.Send(Message.Write('S'));
            while (_messages.Receive().Type != 'Z')
            {
            }
        }
        catch (DatabaseException)
        {
            // The connection is lost. If that spoiled the answer, reading the answer has already failed.
        }
    }
}
