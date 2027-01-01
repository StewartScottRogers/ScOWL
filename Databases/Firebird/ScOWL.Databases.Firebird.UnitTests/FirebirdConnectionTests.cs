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
}
