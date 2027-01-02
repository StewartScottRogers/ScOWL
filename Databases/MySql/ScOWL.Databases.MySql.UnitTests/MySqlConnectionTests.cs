using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.MySql;

/// <summary>What happens with a server that does not do what it should. A small server here plays it.</summary>
[TestClass]
public sealed class MySqlConnectionTests
{
    private static readonly byte[] Fine = [0, 0, 0, 2, 0, 0, 0];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Query_CancelledAndTheSecondSignInFails_StopsWaiting(bool isMariaDb)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        using ManualResetEventSlim over = new();
        Thread server = new(() => Play(listener, isMariaDb, over, refusesTheSecond: true)) { IsBackground = true };
        server.Start();
        string information = $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Database=shop;Username=me;Password=secret;SslMode=disable";
        try
        {
            using MySqlConnection connection = MySqlConnection.Open(MySqlProvider.ReadSettings(information), isMariaDb, isReadOnly: true);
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

            _ = Assert.ThrowsExactly<OperationCanceledException>(() => connection.Query("SELECT 1", [], cancellation.Token).ToArray());

            Assert.IsLessThan(10, time.Elapsed.TotalSeconds);
        }
        finally
        {
            over.Set();
            server.Join();
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public void Open_CancelledWhileTheServerSaysNothing_StopsWaiting(bool isMariaDb)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        string information = $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Database=shop;Username=me;SslMode=disable";
        using CancellationTokenSource cancellation = new();
        Thread server = new(() =>
        {
            using TcpClient client = listener.AcceptTcpClient();
            cancellation.Cancel();

            // Silent until the client hangs up, which can also show as a reset. Nothing on this thread may go uncaught.
            try
            {
                _ = client.GetStream().Read(new byte[1]);
            }
            catch (IOException)
            {
            }
        })
        { IsBackground = true };
        server.Start();
        Stopwatch time = Stopwatch.StartNew();
        IDatabaseProvider provider = isMariaDb ? new MariaDbProvider() : new MySqlProvider();

        _ = Assert.ThrowsExactly<OperationCanceledException>(() => provider.Open(information, cancellation.Token).Dispose());

        Assert.IsLessThan(10, time.Elapsed.TotalSeconds);
        server.Join();
    }

    // The second connection, which asks the server to stop, is taken into the listener's queue and never answered. With a
    // token of the session, closing the signed-in connection also ends the call.
    // It measures time, so no other test runs beside it.
    [TestMethod]
    [DoNotParallelize]
    [Timeout(60_000)]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void Query_CancelledAndTheRequestToStopGetsNoReply_Ends(bool isMariaDb, bool isSessionCancelled)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        using ManualResetEventSlim over = new();
        Thread server = new(() => Play(listener, isMariaDb, over, refusesTheSecond: false)) { IsBackground = true };
        server.Start();
        string information = $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Database=shop;Username=me;Password=secret;SslMode=disable";
        try
        {
            using CancellationTokenSource cancellation = new();
            using MySqlConnection connection = MySqlConnection.Open(
                MySqlProvider.ReadSettings(information), isMariaDb, isReadOnly: true, isSessionCancelled ? cancellation.Token : default);
            Stopwatch time = new();
            Thread canceller = new(() =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                time.Start();
                cancellation.Cancel();
            })
            { IsBackground = true };
            canceller.Start();

            _ = Assert.ThrowsExactly<OperationCanceledException>(
                () => connection.Query("SELECT 1", [], isSessionCancelled ? default : cancellation.Token).ToArray());

            Assert.IsLessThan(8, time.Elapsed.TotalSeconds);
        }
        finally
        {
            over.Set();
            server.Join();
        }
    }

    // Lets the first sign in and then never answers its question. Refuses the second, as a server does at a user's limit.
    private static void Play(TcpListener listener, bool isMariaDb, ManualResetEventSlim over, bool refusesTheSecond)
    {
        using TcpClient first = listener.AcceptTcpClient();
        NetworkStream stream = first.GetStream();
        Greet(stream, isMariaDb);
        Send(stream, 2, Fine);

        // The statements that set up a session that only reads.
        const int SetUpStatements = 5;
        for (int statement = 0; statement < SetUpStatements; statement++)
        {
            ReadPacket(stream);
            Send(stream, 1, Fine);
        }

        using TcpClient? second = refusesTheSecond ? listener.AcceptTcpClient() : null;
        if (second is not null)
        {
            Greet(second.GetStream(), isMariaDb);
            Send(second.GetStream(), 2, [0xFF, 0xB3, 0x04, .. "#42000Too many connections for this user."u8]);
        }

        // Silent and open, as a server is that goes on with the question.
        _ = over.Wait(TimeSpan.FromSeconds(60));
    }

    private static void Greet(NetworkStream stream, bool isMariaDb)
    {
        byte[] version = Encoding.ASCII.GetBytes(isMariaDb ? "11.4.0-MariaDB\0" : "8.4.0\0");
        byte[] hello =
        [
            10, .. version, 7, 0, 0, 0,
            .. "12345678"u8, 0,
            0x00, 0x82, 45, 2, 0, 0x08, 0x00, 21,
            .. new byte[10],
            .. "123456789012"u8, 0,
            .. "mysql_native_password\0"u8,
        ];
        Send(stream, 0, hello);
        ReadPacket(stream);
    }

    private static void Send(NetworkStream stream, byte number, byte[] content) =>
        stream.Write([(byte)content.Length, (byte)(content.Length >> 8), 0, number, .. content]);

    private static void ReadPacket(NetworkStream stream)
    {
        byte[] header = new byte[4];
        stream.ReadExactly(header);
        stream.ReadExactly(new byte[header[0] | (header[1] << 8)]);
    }
}
