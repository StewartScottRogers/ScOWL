using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.Firebird;

/// <summary>An open connection, over Firebird's own network protocol. Use it from one thread at a time.</summary>
internal sealed class FirebirdConnection : IDisposable
{
    // What a message asks for or answers. The numbers are the protocol's own.
    private const int Connect = 1;
    private const int Reject = 4;
    private const int Response = 9;
    private const int Attach = 19;
    private const int Create = 20;
    private const int Detach = 21;
    private const int StartTransaction = 29;
    private const int CommitAndGoOn = 50;
    private const int AllocateStatement = 62;
    private const int Execute = 63;
    private const int Fetch = 65;
    private const int FetchedRow = 66;
    private const int FreeStatement = 67;
    private const int Prepare = 68;
    private const int Nothing = 71;
    private const int DropDatabase = 81;
    private const int Cancel = 91;
    private const int GoOnSigningIn = 92;
    private const int AcceptWithData = 94;
    private const int StartEncryption = 96;
    private const int AcceptIfSignedIn = 98;

    // Version 16 of the protocol came with Firebird 4, and later servers still speak it.
    private const int ProtocolVersion = 0x8010;
    private const int AnswerEveryMessage = 3;
    private const int AnyComputer = 1;

    private const int NoMoreRows = 100;
    private const int RowsAtOnce = 200;
    private const int LongestShortPart = 255;
    private const int LongestText = 32_764;

    private readonly WireStream _stream;
    private readonly Socket _socket;
    private readonly bool _isReadOnly;
    private int _database;
    private int _transaction;
    private bool _isBusy;
    private CancellationToken _session;
    private IDisposable? _closing;

    private FirebirdConnection(Socket socket, bool isReadOnly)
    {
        _stream = new WireStream(new NetworkStream(socket, ownsSocket: true));
        _socket = socket;
        _isReadOnly = isReadOnly;
    }

    /// <summary>Connects and signs in.</summary>
    /// <param name="settings">Where to and who as.</param>
    /// <param name="isReadOnly">Whether Firebird must refuse every change.</param>
    /// <param name="isNew">Whether to create the database, which only tests do.</param>
    /// <param name="session">Stops this, and every statement without a token of its own.</param>
    internal static FirebirdConnection Open(ConnectionSettings settings, bool isReadOnly, bool isNew = false, CancellationToken session = default)
    {
        Socket socket = ServerSocket.Connect(settings, "Firebird", session);
        try
        {
            // While signing in, there is nothing that the server could be told to stop.
            using IDisposable signingIn = ServerSocket.CloseWhenCancelled(socket, TimeSpan.Zero, session);
            socket.ReceiveTimeout = ServerSocket.SecondsToConnect * 1_000;
            FirebirdConnection connection = new(socket, isReadOnly);
            connection.SignIn(settings);
            connection.OpenDatabase(settings, isNew);

            // From here on, a slow answer is only a slow question.
            socket.ReceiveTimeout = 0;
            connection._session = session;
            connection._closing = ServerSocket.CloseWhenCancelled(socket, TimeSpan.FromSeconds(ServerSocket.SecondsToStop), session);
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
        int? allocated = null;
        const int StopTheQuestion = 3;
        Interruption interruption = ServerSocket.StopWhenCancelled(_socket, () => SendCancel(StopTheQuestion), cancellationToken);
        try
        {
            int statement = Ask(new WireWriter().Number(AllocateStatement).Number(_database)).Handle;
            allocated = statement;
            ResultColumn[] columns = PrepareStatement(statement, sql);
            _ = Ask(WriteExecute(statement, parameters));
            bool hasMore = columns.Length > 0;
            while (hasMore)
            {
                // All of these are read before the first goes out, so a question can stop early at any time.
                (List<object?[]> rows, hasMore) = FetchRows(statement, columns);
                foreach (object?[] row in rows)
                {
                    yield return row;
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
        finally
        {
            interruption.Dispose();
            Finish(allocated, interruption.WasUsed);
            _isBusy = false;
        }
    }

    /// <summary>Deletes the whole database, which only tests do.</summary>
    internal void Drop()
    {
        _ = Ask(new WireWriter().Number(DropDatabase).Number(_database));
        _stream.Dispose();
    }

    public void Dispose()
    {
        _closing?.Dispose();
        if (!_stream.IsLost)
        {
            try
            {
                _stream.Send(new WireWriter().Number(Detach).Number(_database));
            }
            catch (Exception exception) when (exception is DatabaseException or ObjectDisposedException)
            {
                // The server has gone already, and saying goodbye is only polite.
            }
        }

        _stream.Dispose();
    }

    private void SignIn(ConnectionSettings settings)
    {
        SrpSignIn signIn = SrpSignIn.Create(ReadUser(settings.User), settings.Password ?? string.Empty);
        _stream.Send(new WireWriter()
            .Number(Connect).Number(Attach).Number(3).Number(AnyComputer)
            .Text(settings.Database)
            .Number(1)
            .Bytes(WriteUser(settings, signIn))
            .Number(ProtocolVersion).Number(AnyComputer).Number(0).Number(AnswerEveryMessage).Number(1));

        int answer = ReadKind();
        if (answer is not (AcceptIfSignedIn or AcceptWithData))
        {
            throw answer switch
            {
                Response => ReadResponse().Error ?? _stream.NotUnderstood(),
                Reject => new DatabaseException("This Firebird server is too old for ScOWL, which needs version 4 or later, or it does not allow Firebird's Srp sign-in."),
                _ => _stream.NotUnderstood(),
            };
        }

        _ = (_stream.ReadNumber(), _stream.ReadNumber(), _stream.ReadNumber());
        byte[] challenge = _stream.ReadBytes();
        string kind = ReadText();
        _ = (_stream.ReadNumber(), _stream.ReadBytes());

        // The server can prefer another kind than the one offered first. It then wants to start again with that one.
        if (challenge.Length == 0)
        {
            SendSignIn(signIn.PublicKey, kind);
            (challenge, kind) = ReadKind() switch
            {
                GoOnSigningIn => ReadChallenge(),
                Response => throw ReadResponse().Error ?? _stream.NotUnderstood(),
                _ => throw _stream.NotUnderstood(),
            };
        }

        (string proof, byte[] key) = signIn.Answer(kind, challenge);
        SendSignIn(proof, kind);
        int outcome = ReadKind();
        if (outcome == GoOnSigningIn)
        {
            throw new DatabaseException("The server did not accept the user name and the password.");
        }

        byte[] ciphers = outcome == Response ? ReadOrThrow().Data : throw _stream.NotUnderstood();
        Encrypt(settings.Encryption, key, ciphers);
    }

    private (byte[] Challenge, string Kind) ReadChallenge()
    {
        byte[] challenge = _stream.ReadBytes();
        string kind = ReadText();
        _ = (_stream.ReadBytes(), _stream.ReadBytes());
        return (challenge, kind);
    }

    private void SendSignIn(string content, string kind) =>
        _stream.Send(new WireWriter().Number(GoOnSigningIn).Text(content).Text(kind).Text(SrpSignIn.Kinds).Number(0));

    // Only a server that knows the user can have the key, so this also proves that it is the right server.
    private void Encrypt(Encryption wanted, byte[] key, byte[] ciphers)
    {
        if (wanted == Encryption.Disable)
        {
            return;
        }

        foreach (string cipher in new[] { "ChaCha64", "ChaCha" })
        {
            if (FindNonce(ciphers, cipher) is not byte[] nonce)
            {
                continue;
            }

            _stream.Send(new WireWriter().Number(StartEncryption).Text(cipher).Text("Symmetric"));
            _stream.Encrypt(SHA256.HashData(key), nonce);
            _ = ReadKind() == Response ? ReadOrThrow() : throw _stream.NotUnderstood();
            return;
        }

        if (wanted != Encryption.Prefer)
        {
            throw new DatabaseException("The server cannot encrypt with ChaCha, the only way that ScOWL has for Firebird.");
        }
    }

    // A list of parts, each with its kind and its length. One kind names a cipher, then a zero, then the bytes it starts with.
    private static byte[]? FindNonce(ReadOnlySpan<byte> ciphers, string cipher)
    {
        const int CipherAndNonce = 3;
        const int HeaderLength = 2;
        const int ShortNonce = 8;
        const int LongNonce = 16;
        byte[] start = [.. Encoding.ASCII.GetBytes(cipher), 0];
        while (ciphers.Length >= HeaderLength && ciphers.Length >= HeaderLength + ciphers[1])
        {
            ReadOnlySpan<byte> part = ciphers.Slice(HeaderLength, ciphers[1]);
            if (ciphers[0] == CipherAndNonce && part.StartsWith(start) && part.Length - start.Length is ShortNonce or LongNonce)
            {
                return part[start.Length..].ToArray();
            }

            ciphers = ciphers[(HeaderLength + ciphers[1])..];
        }

        return null;
    }

    private void OpenDatabase(ConnectionSettings settings, bool isNew)
    {
        const byte FirstVersion = 1;
        const byte UserName = 28;
        const byte LetterSet = 48;
        const byte LetterSetOfNewDatabase = 68;
        const byte NamesAreUtf8 = 77;
        const byte TimeZone = 91;
        const byte Conversions = 93;
        const string Utf8 = "UTF8";

        // Decimals of 34 digits have a form of their own, and .NET has nothing that large. As texts, they are easy to read.
        List<byte> options =
        [
            FirstVersion,
            .. Part(LetterSet, Utf8),
            .. Part(UserName, ReadUser(settings.User)),
            .. Part(NamesAreUtf8, string.Empty),
            .. Part(TimeZone, "UTC"),
            .. Part(Conversions, "decfloat to varchar;time with time zone to varchar"),
        ];
        if (isNew)
        {
            options.AddRange(Part(LetterSetOfNewDatabase, Utf8));
        }

        _database = Ask(new WireWriter().Number(isNew ? Create : Attach).Number(0).Text(settings.Database).Bytes([.. options])).Handle;

        // Every question sees the database as it was at the start of the first one. Only the last byte differs.
        const byte Version = 3;
        const byte Snapshot = 2;
        const byte Wait = 6;
        const byte Read = 8;
        const byte Write = 9;
        _transaction = Ask(new WireWriter().Number(StartTransaction).Number(_database).Bytes([Version, Snapshot, Wait, _isReadOnly ? Read : Write])).Handle;
    }

    private ResultColumn[] PrepareStatement(int statement, string sql)
    {
        const int Dialect = 3;
        const int LongestDescription = 65_535;
        const byte Columns = 4;
        const byte DescribeEach = 7;
        const byte Next = 9;
        const byte Type = 11;
        const byte SubType = 12;
        const byte Scale = 13;
        const byte Length = 14;
        const byte EndOfEach = 8;
        const byte End = 1;
        byte[] description = Ask(new WireWriter()
            .Number(Prepare).Number(_transaction).Number(statement).Number(Dialect)
            .Text(sql)
            .Bytes([Columns, DescribeEach, Next, Type, SubType, Scale, Length, EndOfEach])
            .Number(LongestDescription)).Data;

        List<ResultColumn> columns = [];
        int place = 0;
        while (place < description.Length && description[place] != End)
        {
            byte item = description[place++];
            if (item is Columns or EndOfEach)
            {
                continue;
            }

            if (item is not (DescribeEach or Next or Type or SubType or Scale or Length) || place + sizeof(ushort) > description.Length)
            {
                throw new DatabaseException("The question has more columns than Firebird can describe.");
            }

            int length = BinaryPrimitives.ReadUInt16LittleEndian(description.AsSpan(place));
            int value = ReadLittle(description.AsSpan(place + sizeof(ushort), length));
            place += sizeof(ushort) + length;
            if (item == Next)
            {
                columns.Add(default);
            }
            else if (item != DescribeEach)
            {
                columns[^1] = item switch
                {
                    // An odd number says that the value can be NULL.
                    Type => columns[^1] with { Type = (ValueType)(value & ~1) },
                    SubType => columns[^1] with { LetterSet = value },
                    Scale => columns[^1] with { Scale = value },
                    _ => columns[^1] with { Length = value },
                };
            }
        }

        return [.. columns];
    }

    private static int ReadLittle(ReadOnlySpan<byte> bytes) => bytes.Length switch
    {
        sizeof(int) => BinaryPrimitives.ReadInt32LittleEndian(bytes),
        sizeof(short) => BinaryPrimitives.ReadInt16LittleEndian(bytes),
        _ => 0,
    };

    private WireWriter WriteExecute(int statement, IReadOnlyList<object> parameters)
    {
        WireWriter message = new WireWriter().Number(Execute).Number(statement).Number(_transaction);
        if (parameters.Count == 0)
        {
            message.Number(0).Number(0).Number(0);
        }
        else
        {
            const int BitsInAByte = 8;
            message.Bytes(Describe([.. parameters.Select(DescribeValue)])).Number(0).Number(1);

            // One bit for each value that is NULL, and none is.
            message.Fixed(new byte[(parameters.Count + BitsInAByte - 1) / BitsInAByte]);
            foreach (object value in parameters)
            {
                WriteValue(message, value);
            }
        }

        const int NoTimeLimit = 0;
        return message.Number(NoTimeLimit);
    }

    private static ResultColumn DescribeValue(object value) => value switch
    {
        long => new ResultColumn(ValueType.Int64, 0, 0, sizeof(long)),
        double => new ResultColumn(ValueType.Double, 0, 0, sizeof(double)),
        bool => new ResultColumn(ValueType.Truth, 0, 0, 1),
        decimal exact => ResultColumn.ForText(exact.ToString(CultureInfo.InvariantCulture).Length),
        string text when Encoding.UTF8.GetByteCount(text) is int length => length <= LongestText
            ? ResultColumn.ForText(length)
            : throw new DatabaseException($"A text in the question is longer than the {LongestText} bytes that Firebird takes."),
        _ => throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database."),
    };

    private static void WriteValue(WireWriter message, object value) => _ = value switch
    {
        long whole => message.LongNumber(whole),
        double real => message.LongNumber(BitConverter.DoubleToInt64Bits(real)),
        bool truth => message.Fixed([truth ? (byte)1 : (byte)0]),
        _ => message.Text(Convert.ToString(value, CultureInfo.InvariantCulture)!),
    };

    // Firebird describes a row in the binary language that its programs were once compiled to: each value, and whether it is NULL.
    private static byte[] Describe(ResultColumn[] columns)
    {
        const byte Version = 5;
        const byte Begin = 2;
        const byte Message = 4;
        const byte ShortNumber = 7;
        const byte End = 255;
        const byte EndOfAll = 76;
        return
        [
            Version, Begin, Message, 0, .. ResultColumn.Short(2 * columns.Length),
            .. columns.SelectMany(column => (byte[])[.. column.Description, ShortNumber, 0]),
            End, EndOfAll,
        ];
    }

    private (List<object?[]> Rows, bool HasMore) FetchRows(int statement, ResultColumn[] columns)
    {
        const int BitsInAByte = 8;
        _stream.Send(new WireWriter().Number(Fetch).Number(statement).Bytes(Describe(columns)).Number(0).Number(RowsAtOnce));
        List<object?[]> rows = [];
        while (true)
        {
            int answer = ReadKind();
            if (answer != FetchedRow)
            {
                throw answer == Response ? ReadResponse().Error ?? _stream.NotUnderstood() : _stream.NotUnderstood();
            }

            int status = _stream.ReadNumber();
            int count = _stream.ReadNumber();
            if (status == NoMoreRows || count == 0)
            {
                return (rows, status != NoMoreRows);
            }

            byte[] missing = _stream.ReadFixed((columns.Length + BitsInAByte - 1) / BitsInAByte);
            object?[] row = new object?[columns.Length];
            for (int index = 0; index < columns.Length; index++)
            {
                bool isMissing = (missing[index / BitsInAByte] & (1 << (index % BitsInAByte))) != 0;
                row[index] = isMissing ? null : columns[index].Read(_stream);
            }

            rows.Add(row);
        }
    }

    // Firebird reads this even while it works on a question, and does not answer it.
    private void SendCancel(int kind) => _stream.Send(new WireWriter().Number(Cancel).Number(kind));

    private void Finish(int? statement, bool wasStopped)
    {
        if (_stream.IsLost)
        {
            return;
        }

        try
        {
            if (wasStopped)
            {
                // The request can arrive after the question has ended. Turning such requests off and on again forgets it.
                const int Off = 1;
                const int On = 2;
                SendCancel(Off);
                SendCancel(On);
            }

            const int Drop = 2;
            if (statement is int allocated)
            {
                _ = Ask(new WireWriter().Number(FreeStatement).Number(allocated).Number(Drop));
            }

            if (!_isReadOnly)
            {
                _ = Ask(new WireWriter().Number(CommitAndGoOn).Number(_transaction));
            }
        }
        catch (DatabaseException) when (wasStopped)
        {
            // A server that no longer answers has its connection closed. The caller hears that the question was stopped.
        }
    }

    private (int Handle, byte[] Data) Ask(WireWriter message)
    {
        _stream.Send(message);
        return ReadKind() == Response ? ReadOrThrow() : throw _stream.NotUnderstood();
    }

    private (int Handle, byte[] Data) ReadOrThrow()
    {
        (int handle, byte[] data, DatabaseException? error) = ReadResponse();
        return error is null ? (handle, data) : throw error;
    }

    private (int Handle, byte[] Data, DatabaseException? Error) ReadResponse()
    {
        int handle = _stream.ReadNumber();
        _ = _stream.ReadLongNumber();
        return (handle, _stream.ReadBytes(), ServerErrors.Read(_stream));
    }

    // The server sends an empty message now and then, only to show that it is still there.
    private int ReadKind()
    {
        int kind;
        do
        {
            kind = _stream.ReadNumber();
        }
        while (kind == Nothing);

        return kind;
    }

    private string ReadText() => Encoding.UTF8.GetString(_stream.ReadBytes());

    private static byte[] WriteUser(ConnectionSettings settings, SrpSignIn signIn)
    {
        const byte Data = 7;
        const byte Kind = 8;
        const byte Login = 9;
        const byte Kinds = 10;
        const byte Encrypts = 11;
        const int LongestChunk = LongestShortPart - 1;
        byte[][] chunks = [.. Encoding.ASCII.GetBytes(signIn.PublicKey).Chunk(LongestChunk)];
        byte encrypts = settings.Encryption switch
        {
            Encryption.Disable => 0,
            Encryption.Prefer => 1,
            _ => 2,
        };
        return
        [
            .. Part(Login, ReadUser(settings.User)),
            .. Part(Kind, "Srp256"),
            .. Part(Kinds, SrpSignIn.Kinds),
            .. chunks.SelectMany((chunk, number) => Part(Data, [(byte)number, .. chunk])),
            .. Part(Encrypts, [encrypts, 0, 0, 0]),
        ];
    }

    // As in SQL, a name without quotes is in capitals.
    private static string ReadUser(string user)
    {
        const char Quote = '"';
        return user.Length > 1 && user[0] == Quote && user[^1] == Quote ? user[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal) : user.ToUpperInvariant();
    }

    private static byte[] Part(byte kind, string text) => Part(kind, Encoding.UTF8.GetBytes(text));

    private static byte[] Part(byte kind, byte[] content) => content.Length <= LongestShortPart
        ? [kind, (byte)content.Length, .. content]
        : throw new DatabaseException("The user name is too long for Firebird.");
}
