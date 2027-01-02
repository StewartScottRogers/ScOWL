using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Firebird;

[TestClass]
public sealed class FirebirdConnectionTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void Open_CancelledWhileTheServerSaysNothing_StopsWaiting()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        string information = $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Database=shop;Username=me;Password=secret";
        using CancellationTokenSource cancellation = new();
        Thread server = new(() =>
        {
            using TcpClient client = listener.AcceptTcpClient();
            cancellation.Cancel();

            // Silent until the client hangs up, which can also show as a reset. Nothing on this thread may go uncaught.
            NetworkStream stream = client.GetStream();
            try
            {
                while (stream.Read(new byte[4096]) > 0)
                {
                }
            }
            catch (IOException)
            {
            }
        })
        { IsBackground = true };
        server.Start();
        Stopwatch time = Stopwatch.StartNew();
        IDatabaseProvider provider = new FirebirdProvider();

        _ = Assert.ThrowsExactly<OperationCanceledException>(() => provider.Open(information, cancellation.Token).Dispose());

        Assert.IsLessThan(10, time.Elapsed.TotalSeconds);
        server.Join();
    }

    // The server signs the client in, and then answers nothing. With a token of the session, the call ends although the
    // statement is not yet there. With a token of its own, the request to stop gets no reply.
    // It measures time, so no other test runs beside it.
    [TestMethod]
    [DoNotParallelize]
    [Timeout(60_000)]
    [DataRow(false)]
    [DataRow(true)]
    public void Query_CancelledWhenTheServerNoLongerAnswers_Ends(bool isSessionCancelled)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        Thread server = new(() => SignInAndSayNoMore(listener)) { IsBackground = true };
        server.Start();
        string information = $"Host=127.0.0.1;Port={((IPEndPoint)listener.LocalEndpoint).Port};Database=shop;Username=me;Password=secret;SslMode=disable";
        using CancellationTokenSource cancellation = new();
        using (FirebirdConnection connection = FirebirdConnection.Open(
            FirebirdProvider.ReadSettings(information), isReadOnly: true, session: isSessionCancelled ? cancellation.Token : default))
        {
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

        server.Join();
    }

    // Every answer of the sign-in goes out at once, and the client reads each when it is ready for it.
    private static void SignInAndSayNoMore(TcpListener listener)
    {
        const int Response = 9;
        const int AcceptWithData = 94;
        using TcpClient client = listener.AcceptTcpClient();
        NetworkStream stream = client.GetStream();
        byte[] challenge = [4, 0, .. "salt"u8, 1, 0, (byte)'2'];
        stream.Write(new WireWriter().Number(AcceptWithData).Number(0).Number(0).Number(0).Bytes(challenge).Text("Srp256").Number(0).Bytes([]).ToArray());
        for (int handle = 0; handle < 3; handle++)
        {
            // The password was right, the database is open and a transaction has started.
            stream.Write(new WireWriter().Number(Response).Number(handle).LongNumber(0).Bytes([]).Number(0).ToArray());
        }

        try
        {
            while (stream.Read(new byte[4096]) > 0)
            {
            }
        }
        catch (IOException)
        {
            // The client closed the connection, which can also show as a reset.
        }
    }
}
