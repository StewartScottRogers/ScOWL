using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>What happens with servers that are broken, or not to be trusted. A small server here plays them.</summary>
[TestClass]
public sealed class PostgreSqlConnectionTests
{
    private static readonly byte[] Accepted = [.. SignInRequest(0), .. Message.Write('Z', "I"u8.ToArray())];

    [TestMethod]
    [DataRow("prefer")]
    [DataRow("require")]
    public void Open_CertificateNobodyKnows_IsFineUnlessItMustBeValid(string mode)
    {
        Exception? serverFault = Serve(stream => stream.Write(Accepted), encrypts: true, port => Open(port, mode).Dispose());

        Assert.IsNull(serverFault);
    }

    // It takes every thread of the shared pool, so no other test may run beside it.
    [TestMethod]
    [DoNotParallelize]
    public void Open_NoFreeThreadInThePool_NeedsNone()
    {
        ThreadPool.GetMinThreads(out int fewest, out _);
        ThreadPool.GetMaxThreads(out int most, out int mostForPorts);
        // Never disposed: a thread that starts late still waits on it.
        ManualResetEventSlim release = new();
        int few = Math.Max(fewest, Environment.ProcessorCount);
        try
        {
            Assert.IsTrue(ThreadPool.SetMaxThreads(few, mostForPorts));
            for (int taken = 0; taken < few; taken++)
            {
                _ = ThreadPool.UnsafeQueueUserWorkItem(_ => release.Wait(), null);
            }

            Exception? serverFault = Serve(stream => stream.Write(Accepted), encrypts: true, port => Open(port, "require").Dispose());

            Assert.IsNull(serverFault);
        }
        finally
        {
            release.Set();
            _ = ThreadPool.SetMaxThreads(most, mostForPorts);
        }
    }

    [TestMethod]
    public void Open_CertificateNobodyKnows_IsRefusedWhenItMustBeValid()
    {
        Assert.Contains("certificate is not valid", FailureOf(stream => stream.Write(Accepted), encrypts: true, "verify-full"));
    }

    [TestMethod]
    public void Open_ServerThatSkipsItsProof_IsRefused()
    {
        string failure = FailureOf(
            stream =>
            {
                stream.Write(SignInRequest(10, "SCRAM-SHA-256\0\0"));
                ReadMessage(stream);
                stream.Write(Accepted);
            });

        Assert.Contains("did not finish the sign-in", failure);
    }

    [TestMethod]
    [DataRow(7, "", "kind of sign-in that ScOWL does not support")]
    [DataRow(10, "OTHER\0\0", "does not offer SCRAM-SHA-256")]
    public void Open_UnknownSignIn_IsRefused(int kind, string details, string expected)
    {
        Assert.Contains(expected, FailureOf(stream => stream.Write(SignInRequest(kind, details))));
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(5)]
    public void Open_OlderSignIns_SendWhatTheServerExpects(int kind)
    {
        string sent = string.Empty;
        Serve(
            stream =>
            {
                stream.Write(SignInRequest(kind, kind == 5 ? "salt" : string.Empty));
                sent = Encoding.UTF8.GetString(ReadMessage(stream));
                stream.Write(Accepted);
            },
            encrypts: false,
            port => Open(port).Dispose());

        string inner = Convert.ToHexStringLower(MD5.HashData("secretme"u8));
        string hashed = $"md5{Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(inner + "salt")))}\0";
        Assert.AreEqual(kind == 5 ? hashed : "secret\0", sent);
    }

    [TestMethod]
    public void Open_NotPostgreSql_IsRefused()
    {
        Assert.Contains("does not answer as PostgreSQL does", FailureOf(stream => stream.Write("HTTP/1.1 400 Bad Request\r\n"u8)));
    }

    [TestMethod]
    public void Open_ServerThatHangsUp_SaysSo()
    {
        Assert.Contains("was lost", FailureOf(stream => stream.Dispose()));
    }

    [TestMethod]
    public void Open_NobodyListens_DoesNotRepeatTheAddress()
    {
        // No system gives this port to a program that asks for any free one, so no other test can listen on it.
        const int NobodysPort = 1;

        DatabaseException exception = Assert.ThrowsExactly<DatabaseException>(() => Open(NobodysPort));

        Assert.StartsWith("Cannot reach the PostgreSQL server", exception.Message);
        Assert.DoesNotContain("127.0.0.1", exception.ToString().Split(Environment.NewLine)[0]);
    }

    [TestMethod]
    public void Query_ConnectionLostHalfway_IsAnErrorAndNotAShortAnswer()
    {
        byte[] row = Message.Write('D', Message.ShortNumber(1), Message.Number(1), "7"u8.ToArray());
        byte[] types = Message.Write('T', Message.ShortNumber(1), Message.Text("n"), new byte[6], Message.Number(23), new byte[8]);
        Serve(
            stream =>
            {
                stream.Write(Accepted);

                // Whoever closes a connection with something unread in it can take the row away from the other side again.
                const int MessagesOfAQuestion = 5;
                for (int message = 0; message < MessagesOfAQuestion; message++)
                {
                    ReadMessage(stream);
                }

                stream.Write([.. types, .. row]);
            },
            encrypts: false,
            port =>
            {
                using PostgreSqlConnection connection = Open(port);
                List<object?> read = [];

                Assert.ThrowsExactly<DatabaseException>(() => read.AddRange(connection.Query("SELECT", [], CancellationToken.None).Select(values => values[0]).Select(Remember)));

                Assert.AreEqual(1, _remembered);
            });
    }

    // Without encryption nobody listens for the second connection. With it, the server refuses to encrypt that one.
    [TestMethod]
    [DataRow("disable")]
    [DataRow("require")]
    public void Query_CancelledAndTheServerCannotBeTold_StopsWaiting(string mode)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        bool encrypts = mode == "require";
        using ManualResetEventSlim over = new();
        Thread server = new(() =>
        {
            using TcpClient client = listener.AcceptTcpClient();
            using Stream stream = encrypts ? Encrypt(client.GetStream()) : client.GetStream();
            ReadBody(stream);
            stream.Write(Accepted);
            if (encrypts)
            {
                using TcpClient second = listener.AcceptTcpClient();
                ReadBody(second.GetStream());
                second.GetStream().WriteByte((byte)'N');
            }
            else
            {
                listener.Stop();
            }

            // Silent and open, as a server is that goes on with the question.
            _ = over.Wait(TimeSpan.FromSeconds(60));
        })
        { IsBackground = true };
        server.Start();
        try
        {
            using PostgreSqlConnection connection = Open(((IPEndPoint)listener.LocalEndpoint).Port, mode);
            using CancellationTokenSource cancellation = new();

            // A thread of its own. A timer waits for the shared pool, which other tests can fill for many seconds.
            Thread canceller = new(() =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                cancellation.Cancel();
            })
            { IsBackground = true };
            canceller.Start();
            Stopwatch time = Stopwatch.StartNew();

            _ = Assert.ThrowsExactly<OperationCanceledException>(() => connection.Query("SELECT", [], cancellation.Token).ToArray());

            Assert.IsLessThan(10, time.Elapsed.TotalSeconds);
        }
        finally
        {
            over.Set();
            server.Join();
        }
    }

    // The server takes the request to stop, and neither answers it nor stops the question.
    // It measures time, so no other test runs beside it.
    [TestMethod]
    [DoNotParallelize]
    [Timeout(60_000)]
    public void Query_CancelledAndTheRequestToStopGetsNoReply_Ends()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        using ManualResetEventSlim over = new();
        Thread server = new(() =>
        {
            using TcpClient client = listener.AcceptTcpClient();
            using Stream stream = client.GetStream();
            ReadBody(stream);
            stream.Write(Accepted);
            _ = over.Wait(TimeSpan.FromSeconds(60));
        })
        { IsBackground = true };
        server.Start();
        try
        {
            // The listener takes the second connection into its queue, and nobody ever reads it.
            using PostgreSqlConnection connection = Open(((IPEndPoint)listener.LocalEndpoint).Port);
            using CancellationTokenSource cancellation = new();
            Stopwatch time = new();
            Thread canceller = new(() =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                time.Start();
                cancellation.Cancel();
            })
            { IsBackground = true };
            canceller.Start();

            _ = Assert.ThrowsExactly<OperationCanceledException>(() => connection.Query("SELECT", [], cancellation.Token).ToArray());

            Assert.IsLessThan(8, time.Elapsed.TotalSeconds);
        }
        finally
        {
            over.Set();
            server.Join();
        }
    }

    private int _remembered;

    private object? Remember(object? value)
    {
        _remembered++;
        return value;
    }

    private static byte[] SignInRequest(int kind, string details = "") => Message.Write('R', Message.Number(kind), Encoding.UTF8.GetBytes(details));

    private static PostgreSqlConnection Open(int port, string mode = "disable") =>
        PostgreSqlConnection.Open(PostgreSqlProvider.ReadSettings($"Host=127.0.0.1;Port={port};Username=me;Password=secret;SslMode={mode}"), isReadOnly: true);

    private static string FailureOf(Action<Stream> behaviour, bool encrypts = false, string mode = "disable")
    {
        string message = string.Empty;
        Serve(behaviour, encrypts, port => message = Assert.ThrowsExactly<DatabaseException>(() => Open(port, mode).Dispose()).Message);
        return message;
    }

    // Takes one connection, reads how it starts, and then does what the test wants. Returns what went wrong at the server, if anything did.
    private static Exception? Serve(Action<Stream> behaviour, bool encrypts, Action<int> useClient)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();

        // A thread of its own. With Task.Run, the server waits for the shared pool, which other tests can fill
        // for longer than the client waits for an answer.
        Task<Exception?> server = Task.Factory.StartNew<Exception?>(
            () =>
            {
                try
                {
                    using TcpClient client = listener.AcceptTcpClient();
                    using Stream stream = encrypts ? Encrypt(client.GetStream()) : client.GetStream();
                    ReadBody(stream);
                    behaviour(stream);
                    return null;
                }
                catch (Exception exception) when (exception is IOException or System.Security.Authentication.AuthenticationException)
                {
                    return exception;
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        useClient(((IPEndPoint)listener.LocalEndpoint).Port);
        return server.GetAwaiter().GetResult();
    }

    private static SslStream Encrypt(NetworkStream stream)
    {
        ReadBody(stream);
        stream.WriteByte((byte)'S');
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        // Windows cannot serve with a key that exists only in memory.
        X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null);
        SslStream encrypted = new(stream);
        encrypted.AuthenticateAsServer(certificate);
        return encrypted;
    }

    private static byte[] ReadMessage(Stream stream)
    {
        _ = stream.ReadByte();
        return ReadBody(stream);
    }

    private static byte[] ReadBody(Stream stream)
    {
        byte[] length = new byte[4];
        stream.ReadExactly(length);
        byte[] body = new byte[System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(length) - 4];
        stream.ReadExactly(body);
        return body;
    }
}
