using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

/// <summary>An open connection, over MySQL's own network protocol. Use it from one thread at a time.</summary>
internal sealed class MySqlConnection : IDisposable
{
    // What a program can do, as it tells the server. The names are the protocol's own. ScOWL never says that it can send
    // several statements at once, or files of this computer, so no server can ask it to.
    private const uint LongPassword = 0x1;
    private const uint LongFlag = 0x4;
    private const uint ConnectWithDatabase = 0x8;
    private const uint Protocol41 = 0x200;
    private const uint CanEncrypt = 0x800;
    private const uint Transactions = 0x2000;
    private const uint SecureConnection = 0x8000;
    private const uint NamesTheSignIn = 0x80000;
    private const uint Abilities = LongPassword | LongFlag | ConnectWithDatabase | Protocol41 | Transactions | SecureConnection | NamesTheSignIn;

    private const byte Quit = 0x01;
    private const byte RunText = 0x03;
    private const byte Prepare = 0x16;
    private const byte Execute = 0x17;
    private const byte CloseStatement = 0x19;
    private const byte Fetch = 0x1C;

    private const byte Fine = 0x00;
    private const byte MoreToSignIn = 0x01;
    private const byte EndOfRows = 0xFE;
    private const byte Failure = 0xFF;

    private const int HasCursor = 0x40;
    private const int LastRowSent = 0x80;
    private const int LetterSet = 45; // utf8mb4
    private const uint LongestPacket = 1 << 30;

    // The server sends this many rows and then waits, so a question that stops early leaves few rows to throw away.
    private const int RowsAtOnce = 500;

    private readonly PacketStream _packets;
    private readonly Socket _socket;
    private readonly ConnectionSettings _settings;
    private readonly bool _isMariaDb;
    private uint _number;
    private bool _isBusy;
    private bool _isWaiting;
    private CancellationToken _session;
    private IDisposable? _closing;

    private MySqlConnection(Socket socket, ConnectionSettings settings, bool isMariaDb)
    {
        _packets = new PacketStream(new NetworkStream(socket, ownsSocket: true));
        _socket = socket;
        _settings = settings;
        _isMariaDb = isMariaDb;
    }

    /// <summary>Connects and signs in. A cancellation of the session stops this, and every statement without a token of its own.</summary>
    internal static MySqlConnection Open(ConnectionSettings settings, bool isMariaDb, bool isReadOnly, CancellationToken session = default)
    {
        MySqlConnection connection = SignIn(settings, isMariaDb, ServerSocket.SecondsToConnect, session);
        try
        {
            using IDisposable settingUp = ServerSocket.CloseWhenCancelled(connection._socket, TimeSpan.Zero, session);
            connection.SetUp(isReadOnly);

            // From here on, a slow answer is only a slow question.
            connection._socket.ReceiveTimeout = 0;
            connection._session = session;
            connection._closing = ServerSocket.CloseWhenCancelled(connection._socket, TimeSpan.FromSeconds(ServerSocket.SecondsToStop), session);
            return connection;
        }
        catch (Exception exception) when (session.IsCancellationRequested)
        {
            connection._packets.Dispose();
            throw new OperationCanceledException("The session was cancelled.", exception, session);
        }
        catch
        {
            connection._packets.Dispose();
            throw;
        }
    }

    private static MySqlConnection SignIn(ConnectionSettings settings, bool isMariaDb, int secondsToAnswer, CancellationToken session)
    {
        Socket socket = ServerSocket.Connect(settings, isMariaDb ? "MariaDB" : "MySQL", session, secondsToAnswer);
        try
        {
            // While signing in, there is nothing that the server could be told to stop.
            using IDisposable signingIn = ServerSocket.CloseWhenCancelled(socket, TimeSpan.Zero, session);
            socket.ReceiveTimeout = secondsToAnswer * 1_000;
            MySqlConnection connection = new(socket, settings, isMariaDb);
            connection.SignIn();
            return connection;
        }
        catch (Exception exception) when (session.IsCancellationRequested)
        {
            socket.Dispose();
            throw new OperationCanceledException("The session was cancelled.", exception, session);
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
        CancellationToken stop = cancellationToken.CanBeCanceled ? cancellationToken : _session;
        return Interruption.Watch(ReadRows(sql, parameters, stop), stop);
    }

    private IEnumerable<object?[]> ReadRows(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_isBusy)
        {
            throw new InvalidOperationException("The rows of the last question are still being read.");
        }

        _isBusy = true;
        uint statement = 0;
        Interruption interruption = ServerSocket.StopWhenCancelled(_socket, AskToStop, cancellationToken);
        try
        {
            (statement, bool hasRows) = PrepareStatement(sql);
            _packets.SendCommand(WriteExecute(statement, hasRows, parameters));
            PacketReader start = new(ReceiveOrThrow());
            int count = start.ReadLength();
            if (count == 0)
            {
                yield break;
            }

            _isWaiting = true;
            ResultColumn[] columns = [.. Enumerable.Range(0, count).Select(_ => ReadColumn(ReceiveOrThrow()))];
            int status = ReadStatus(ReceiveOrThrow());

            // Without a cursor, every row is already on its way.
            bool hasCursor = (status & HasCursor) != 0;
            while (true)
            {
                if (hasCursor)
                {
                    _isWaiting = false;
                    _packets.SendCommand(new PacketWriter().Byte(Fetch).Number(statement).Number(RowsAtOnce).ToArray());
                    _isWaiting = true;
                }

                byte[] packet = ReceiveOrThrow();
                for (; !IsEnd(packet); packet = ReceiveOrThrow())
                {
                    yield return ReadRow(packet, columns);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                _isWaiting = false;
                if (!hasCursor || (ReadStatus(packet) & LastRowSent) != 0)
                {
                    break;
                }
            }
        }
        finally
        {
            interruption.Dispose();
            Finish(statement, interruption.WasUsed);
            _isBusy = false;
        }
    }

    public void Dispose()
    {
        _closing?.Dispose();
        if (!_packets.IsLost)
        {
            try
            {
                _packets.SendCommand([Quit]);
            }
            catch (DatabaseException)
            {
                // The server has gone already, and saying goodbye is only polite.
            }
        }

        _packets.Dispose();
    }

    private void SignIn()
    {
        PacketReader hello = new(ReceiveOrThrow());
        const int KnownProtocol = 10;
        if (hello.ReadByte() != KnownProtocol)
        {
            throw new DatabaseException("The server does not answer as MySQL does.");
        }

        if (hello.ReadText().Contains("MariaDB", StringComparison.OrdinalIgnoreCase) != _isMariaDb)
        {
            throw new DatabaseException(_isMariaDb ? "This server is MySQL, not MariaDB. Use --database mysql." : "This server is MariaDB, not MySQL. Use --database mariadb.");
        }

        _number = hello.ReadNumber();
        (byte[] challenge, uint serverAbilities, string kind) = ReadHello(hello);
        bool isEncrypted = StartEncryption(_settings, (serverAbilities & CanEncrypt) != 0);
        bool isServerKnown = ServerSocket.IsServerKnown(_socket, isEncrypted, _settings);

        // For a kind that ScOWL does not know, the server gets an empty proof and then names one that suits the user.
        byte[] proof = PasswordProof.Create(kind, _settings.Password ?? string.Empty, challenge) ?? [];
        _packets.Send(WriteAbilities(isEncrypted)
            .Text(_settings.User)
            .Byte(proof.Length)
            .Bytes(proof)
            .Text(_settings.Database)
            .Text(kind)
            .ToArray());
        FinishSignIn(_settings.Password ?? string.Empty, kind, challenge, isEncrypted, isServerKnown);
    }

    private static (byte[] Challenge, uint Abilities, string Kind) ReadHello(PacketReader hello)
    {
        const int FirstLength = 8;
        const int SecondLength = 12;
        const int Reserved = 10;
        byte[] first = hello.ReadBytes(FirstLength).ToArray();
        _ = hello.ReadByte();
        uint abilities = hello.ReadShortNumber();
        _ = hello.ReadByte();
        _ = hello.ReadShortNumber();
        abilities |= (uint)hello.ReadShortNumber() << 16;
        _ = hello.ReadByte();
        _ = hello.ReadBytes(Reserved);
        if ((abilities & (Protocol41 | SecureConnection | NamesTheSignIn)) != (Protocol41 | SecureConnection | NamesTheSignIn))
        {
            throw new DatabaseException("This MySQL server is too old for ScOWL.");
        }

        byte[] second = hello.ReadBytes(SecondLength).ToArray();
        _ = hello.ReadByte();
        return ([.. first, .. second], abilities, hello.ReadText());
    }

    private static PacketWriter WriteAbilities(bool isEncrypted)
    {
        const int Reserved = 23;
        return new PacketWriter()
            .Number(Abilities | (isEncrypted ? CanEncrypt : 0))
            .Number(LongestPacket)
            .Byte(LetterSet)
            .Bytes(new byte[Reserved]);
    }

    private bool StartEncryption(ConnectionSettings settings, bool canEncrypt)
    {
        if (settings.Encryption == Encryption.Disable || (!canEncrypt && settings.Encryption == Encryption.Prefer))
        {
            return false;
        }

        if (!canEncrypt)
        {
            throw new DatabaseException("The server does not encrypt connections, and SslMode asks for it.");
        }

        _packets.Send(WriteAbilities(isEncrypted: true).ToArray());
        _packets.SwitchTo(stream => ServerSocket.Encrypt(stream, settings));
        return true;
    }

    private void FinishSignIn(string password, string kind, byte[] challenge, bool isEncrypted, bool isServerKnown)
    {
        const byte ProofIsEnough = 3;
        const byte NeedsPassword = 4;
        const byte AskForKey = 2;
        for (byte[] packet = ReceiveOrThrow(); packet is not [Fine, ..]; packet = ReceiveOrThrow())
        {
            switch (packet)
            {
                case [EndOfRows, ..]:
                    PacketReader change = new(packet);
                    _ = change.ReadByte();
                    kind = change.ReadText();
                    challenge = change.ReadRest().TrimEnd((byte)0).ToArray();
                    _packets.Send(PasswordProof.Create(kind, password, challenge)
                        ?? throw new DatabaseException($"The server asks for a kind of sign-in that ScOWL does not support. It supports {PasswordProof.Sha2} and {PasswordProof.Native}."));
                    break;
                case [MoreToSignIn, ProofIsEnough]:
                    break;
                case [MoreToSignIn, NeedsPassword] when !isServerKnown:
                    throw new DatabaseException("The server asks for the password itself, and ScOWL cannot be sure who would read it. Use SslMode=verify-full.");
                case [MoreToSignIn, NeedsPassword] when isEncrypted:
                    _packets.Send(new PacketWriter().Text(password).ToArray());
                    break;
                case [MoreToSignIn, NeedsPassword]:
                    _packets.Send([AskForKey]);
                    break;
                case [MoreToSignIn, .. byte[] key] when isServerKnown && !isEncrypted && key.Length > 1:
                    _packets.Send(EncryptPassword(password, challenge, Encoding.ASCII.GetString(key)));
                    break;
                default:
                    throw new DatabaseException("The server does not sign in as MySQL does.");
            }
        }
    }

    private static byte[] EncryptPassword(string password, byte[] challenge, string key)
    {
        try
        {
            return PasswordProof.Encrypt(password, challenge, key);
        }
        catch (Exception exception) when (exception is ArgumentException or CryptographicException)
        {
            throw new DatabaseException("The server sent a key that ScOWL cannot use.", exception);
        }
    }

    // With these settings, values always arrive in the forms that ColumnValues reads. Without the last one, MySQL itself
    // would allow changes. The database's own collation makes a text that ScOWL builds compare like the columns.
    private void SetUp(bool isReadOnly)
    {
        const string Digits = "10";
        RunOnly("SET NAMES utf8mb4");
        RunOnly("SET collation_connection = IF(@@character_set_database = 'utf8mb4', @@collation_database, @@collation_connection)");
        RunOnly($"SET SESSION time_zone = '+00:00', sql_mode = 'NO_ENGINE_SUBSTITUTION', div_precision_increment = {Digits}");

        // MySQL 8.4 can turn NOT EXISTS into a join that gives rows which should not be there. This keeps it from trying.
        RunOnly("SET SESSION optimizer_switch = 'semijoin=off'");
        if (isReadOnly)
        {
            RunOnly("SET SESSION TRANSACTION READ ONLY");
        }
    }

    private void RunOnly(string sql)
    {
        _packets.SendCommand(new PacketWriter().Byte(RunText).Bytes(Encoding.UTF8.GetBytes(sql)).ToArray());
        _ = ReceiveOrThrow();
    }

    private (uint Statement, bool HasRows) PrepareStatement(string sql)
    {
        _packets.SendCommand(new PacketWriter().Byte(Prepare).Bytes(Encoding.UTF8.GetBytes(sql)).ToArray());
        PacketReader reader = new(ReceiveOrThrow());
        _ = reader.ReadByte();
        uint statement = reader.ReadNumber();
        int columns = reader.ReadShortNumber();
        int parameters = reader.ReadShortNumber();

        // What is known of the columns can still change, so only the answer's own description of them counts.
        foreach (int count in new[] { parameters, columns }.Where(count => count > 0))
        {
            for (int number = 0; number <= count; number++)
            {
                _ = ReceiveOrThrow();
            }
        }

        return (statement, columns > 0);
    }

    private static byte[] WriteExecute(uint statement, bool hasRows, IReadOnlyList<object> parameters)
    {
        const int ReadOnlyCursor = 1;
        const int BitsInAByte = 8;

        // MySQL refuses a cursor for a statement without rows.
        PacketWriter packet = new PacketWriter().Byte(Execute).Number(statement).Byte(hasRows ? ReadOnlyCursor : 0).Number(1);
        if (parameters.Count == 0)
        {
            return packet.ToArray();
        }

        _ = packet.Bytes(new byte[(parameters.Count + BitsInAByte - 1) / BitsInAByte]).Byte(1);
        foreach (object value in parameters)
        {
            _ = packet.ShortNumber(TypeOf(value));
        }

        foreach (object value in parameters)
        {
            WriteValue(packet, value);
        }

        return packet.ToArray();
    }

    private static int TypeOf(object value) => value switch
    {
        bool => 1,
        double => 5,
        long => 8,
        decimal => 246,
        string => 253,
        _ => throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database."),
    };

    private static void WriteValue(PacketWriter packet, object value) => _ = value switch
    {
        bool truth => packet.Byte(truth ? 1 : 0),
        double real => packet.LongNumber(BitConverter.DoubleToInt64Bits(real)),
        long whole => packet.LongNumber(whole),
        _ => packet.LengthAndBytes(Encoding.UTF8.GetBytes(Convert.ToString(value, CultureInfo.InvariantCulture)!)),
    };

    private static ResultColumn ReadColumn(byte[] packet)
    {
        const int NamesBefore = 6;
        const int BinaryLetters = 63;
        const int Unsigned = 0x20;
        PacketReader reader = new(packet);
        for (int name = 0; name < NamesBefore; name++)
        {
            _ = reader.ReadLengthAndBytes();
        }

        _ = reader.ReadLength();
        int letters = reader.ReadShortNumber();
        uint length = reader.ReadNumber();
        byte type = reader.ReadByte();
        int flags = reader.ReadShortNumber();
        return new ResultColumn(type, length, (flags & Unsigned) != 0, letters == BinaryLetters);
    }

    private static object?[] ReadRow(byte[] packet, ResultColumn[] columns)
    {
        const int BitsInAByte = 8;
        const int UnusedBits = 2;
        PacketReader reader = new(packet);
        _ = reader.ReadByte();
        byte[] nulls = reader.ReadBytes((columns.Length + UnusedBits + BitsInAByte - 1) / BitsInAByte).ToArray();
        object?[] row = new object?[columns.Length];
        for (int column = 0; column < row.Length; column++)
        {
            int bit = column + UnusedBits;
            bool isNull = (nulls[bit / BitsInAByte] & (1 << (bit % BitsInAByte))) != 0;
            row[column] = isNull ? null : ColumnValues.Read(columns[column], reader);
        }

        return row;
    }

    // A row starts with 0, so nothing else can look like this.
    private static bool IsEnd(byte[] packet) => packet is [EndOfRows, ..];

    private static int ReadStatus(byte[] packet)
    {
        PacketReader reader = new(packet);
        _ = reader.ReadByte();
        _ = reader.ReadShortNumber();
        return reader.ReadShortNumber();
    }

    private byte[] ReceiveOrThrow()
    {
        byte[] packet = _packets.Receive();
        if (packet is [Failure, ..])
        {
            // Nothing follows a failure.
            _isWaiting = false;
            throw ReadError(packet);
        }

        return packet switch
        {
            [] => throw new DatabaseException("The server does not answer as MySQL does."),
            _ => packet,
        };
    }

    private static DatabaseException ReadError(byte[] packet)
    {
        const int StateLength = 6;
        PacketReader reader = new(packet);
        _ = reader.ReadByte();
        _ = reader.ReadShortNumber();
        string text = Encoding.UTF8.GetString(reader.ReadRest());

        // While signing in, the server can fail before it knows that ScOWL expects a state here.
        return new DatabaseException(text.StartsWith('#') && text.Length > StateLength ? text[StateLength..] : text);
    }

    // A busy connection hears nothing, so another one has to say it. The server lets every user stop their own questions.
    private void AskToStop()
    {
        using MySqlConnection other = SignIn(_settings, _isMariaDb, ServerSocket.SecondsToStop, CancellationToken.None);
        other.RunOnly($"KILL QUERY {_number}");
    }

    // Throws away the rows that are still on their way, and lets the server forget the statement.
    private void Finish(uint statement, bool wasStopped)
    {
        if (_packets.IsLost)
        {
            return;
        }

        try
        {
            while (_isWaiting)
            {
                _isWaiting = _packets.Receive() is not ([EndOfRows, ..] or [Failure, ..]);
            }

            if (statement != 0)
            {
                _packets.SendCommand(new PacketWriter().Byte(CloseStatement).Number(statement).ToArray());
            }

            if (wasStopped)
            {
                // The request can arrive after the question has ended. This takes it, instead of the next question.
                RunOnly("DO 0");
            }
        }
        catch (DatabaseException)
        {
            // The connection is lost. If that spoiled the answer, reading the answer has already failed.
        }
    }
}
