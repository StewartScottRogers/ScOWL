using System.Net;
using System.Net.Sockets;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

[TestClass]
[DoNotParallelize]
public class ServerSocketTests
{
    // The pool adds a thread or two in a second, so with this much to do none gets free before the time is over.
    private const int PoolItems = 500;

    private const byte Greeting = 42;

    [TestMethod]
    public void Connect_NoFreeThreadInThePool_StillConnectsAndReceives()
    {
        using TcpListener server = new(IPAddress.Loopback, 0);
        server.Start();
        ConnectionSettings settings = MySqlProvider.ReadSettings($"Host=localhost;Port={((IPEndPoint)server.LocalEndpoint).Port};Database=shop;Username=me");
        Start(() => Greet(server));
        using ManualResetEventSlim release = new();
        using CountdownEvent left = new(PoolItems + 1);
        OccupyThePool(release, left);

        // Without this, a connection that needs the pool would wait for ever.
        Start(() =>
        {
            _ = release.Wait(TimeSpan.FromSeconds(10));
            release.Set();
            _ = left.Signal();
        });
        try
        {
            using Socket socket = ServerSocket.Connect(settings, "MySQL");
            socket.ReceiveTimeout = 5_000;
            byte[] received = new byte[1];

            Assert.AreEqual(1, socket.Receive(received));
            Assert.AreEqual(Greeting, received[0]);
            Assert.IsFalse(release.IsSet, "It had to wait for the pool.");
        }
        finally
        {
            release.Set();
            left.Wait();
        }
    }

    // The greeting comes a little later, so the client has to wait for it.
    private static void Greet(TcpListener server)
    {
        try
        {
            using Socket client = server.AcceptSocket();
            Thread.Sleep(TimeSpan.FromMilliseconds(200));
            _ = client.Send([Greeting]);
        }
        catch (SocketException)
        {
            // The test has failed already, and says why.
        }
    }

    private static void OccupyThePool(ManualResetEventSlim release, CountdownEvent left)
    {
        int working = 0;
        for (int item = 0; item < PoolItems; item++)
        {
            _ = ThreadPool.UnsafeQueueUserWorkItem(
                _ =>
                {
                    _ = Interlocked.Increment(ref working);
                    release.Wait();
                    _ = left.Signal();
                },
                null);
        }

        // A busy computer needs a while to start them.
        _ = SpinWait.SpinUntil(() => Volatile.Read(ref working) >= Environment.ProcessorCount, TimeSpan.FromSeconds(30));
    }

    private static void Start(ThreadStart work) => new Thread(work) { IsBackground = true }.Start();
}
