using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class ThreadingAndAsyncTests
{
    [IllvmTest("async", Name = "Phase5ThreadingAndTcpSockets", Order = 600)]
    public static void TestPhase5ThreadingAndTcpSockets()
    {
        const string code = """
            using System;
            using System.Net.Sockets;
            using System.Threading;
            using System.Runtime;

            public class SharedState
            {
                public int AtomicCounter;
                public int LockedCounter;
                public Lock Guard;

                public SharedState()
                {
                    Guard = new Lock();
                }

                public void Worker()
                {
                    for (int i = 0; i < 2000; i++)
                    {
                        Interlocked.Increment(ref AtomicCounter);
                    }
                    for (int i = 0; i < 500; i++)
                    {
                        using (Guard.EnterScope())
                        {
                            LockedCounter = LockedCounter + 1;
                        }
                    }
                }
            }

            public class EchoServer
            {
                private TcpListener _listener;
                public string Received;

                public EchoServer(TcpListener listener)
                {
                    _listener = listener;
                }

                public void ServeOne()
                {
                    using (TcpClient client = _listener.AcceptTcpClient())
                    {
                        Received = client.ReceiveText(256);
                        client.SendText("ECHO:" + Received);
                    }
                }
            }

            public static class Phase5Program
            {
                private static void RunAll()
                {
                    // 1. 4 线程并发 Interlocked + SRWLOCK + 原子 ARC
                    SharedState state = new SharedState();
                    Thread[] threads = new Thread[4];
                    for (int i = 0; i < 4; i++)
                    {
                        threads[i] = new Thread(state.Worker);
                        threads[i].Start();
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        threads[i].Join();
                    }
                    Console.WriteLine($"Threads={state.AtomicCounter},{state.LockedCounter},{Thread.CurrentThreadId > 0}");

                    // 2. 双线程本地 TCP 服务端/客户端回环通信（纯 Winsock，零 CRT）
                    using (TcpListener listener = new TcpListener(19876))
                    {
                        listener.Start();
                        EchoServer server = new EchoServer(listener);
                        Thread srvThread = new Thread(server.ServeOne);
                        srvThread.Start();

                        string reply;
                        using (TcpClient client = new TcpClient("127.0.0.1", 19876))
                        {
                            client.SendText("ILLVM-TCP");
                            reply = client.ReceiveText(256);
                        }
                        srvThread.Join();
                        Console.WriteLine($"Tcp={server.Received},{reply}");
                    }
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p5_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase5Test", code);
            var exe = Path.Combine(tempDir, "Phase5Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase5 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase5Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase5 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase5 zero ARC memory leaks across threads", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase5 4-thread Interlocked(8000) + Lock(2000)", runOut.Contains("Threads=8000,2000,True"), runOut);
            Assert("Phase5 TCP loopback server/client", runOut.Contains("Tcp=ILLVM-TCP,ECHO:ILLVM-TCP"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [IllvmTest("async", Name = "Module6ThreadingPrimitives", Order = 610)]
    public static void TestModule6ThreadingPrimitives()
    {
        var code = """
            using System;
            using System.Threading;

            public static class Program
            {
                private static ManualResetEventSlim s_ready;
                private static AutoResetEvent s_step;
                private static Mutex s_mutex;
                private static long s_atomic64;
                private static int s_shared;

                private static void Worker()
                {
                    s_ready.Wait();
                    for (int i = 0; i < 200; i++)
                    {
                        Interlocked.Increment(ref s_atomic64);
                        s_mutex.WaitOne();
                        s_shared++;
                        s_mutex.ReleaseMutex();
                    }
                    s_step.Set();
                }

                public static int Main()
                {
                    // 1. ManualResetEventSlim + AutoResetEvent + Mutex + 64-bit Interlocked
                    s_ready = new ManualResetEventSlim(false);
                    s_step = new AutoResetEvent(false);
                    s_mutex = new Mutex(false);
                    s_atomic64 = 0;
                    s_shared = 0;

                    var t1 = new Thread(Worker);
                    var t2 = new Thread(Worker);
                    t1.Start();
                    t2.Start();

                    bool timedOutBeforeSet = !s_ready.Wait(10);
                    s_ready.Set();

                    s_step.WaitOne();
                    s_step.WaitOne();
                    t1.Join();
                    t2.Join();
                    Console.WriteLine($"Sync={timedOutBeforeSet},{Interlocked.Read(ref s_atomic64)},{s_shared}");

                    s_ready.Dispose(); s_ready = null;
                    s_step.Dispose(); s_step = null;
                    s_mutex.Dispose(); s_mutex = null;

                    // 2. SemaphoreSlim + Lock.TryEnter + Volatile
                    using var sem = new SemaphoreSlim(2, 2);
                    bool w1 = sem.Wait(0);
                    bool w2 = sem.Wait(0);
                    bool w3 = sem.Wait(0); // false (count == 0)
                    sem.Release(2);
                    int cntAfter = sem.CurrentCount;

                    using var lk = new Lock();
                    bool tryOk = lk.TryEnter();
                    if (tryOk) lk.Exit();
                    int vSlot = 0;
                    Volatile.Write(ref vSlot, 77);
                    Console.WriteLine($"Sem={w1},{w2},{w3},{cntAfter},TryLock={tryOk},Vol={Volatile.Read(ref vSlot)}");

                    // 3. CancellationTokenSource + OperationCanceledException
                    using var cts = new CancellationTokenSource();
                    var token = cts.Token;
                    bool beforeCancel = token.IsCancellationRequested;
                    cts.Cancel();
                    bool caught = false;
                    try
                    {
                        token.ThrowIfCancellationRequested();
                    }
                    catch (OperationCanceledException)
                    {
                        caught = true;
                    }
                    Console.WriteLine($"Cancel={beforeCancel},{token.IsCancellationRequested},{caught}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m6_thr_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module6ThrTest", code);
            var exe = Path.Combine(tempDir, "Module6ThrTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module6 Threading compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module6ThrTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module6 Threading native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module6 Threading zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module6 ManualResetEventSlim + AutoResetEvent + Mutex + Interlocked64", runOut.Contains("Sync=True,400,400"), runOut);
            Assert("Module6 SemaphoreSlim + Lock.TryEnter + Volatile", runOut.Contains("Sem=True,True,False,2,TryLock=True,Vol=77"), runOut);
            Assert("Module6 CancellationTokenSource + OperationCanceledException", runOut.Contains("Cancel=False,True,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("async", Name = "AsyncPhase1AndPhase2", Order = 620)]
    public static void TestAsyncPhase1AndPhase2()
    {
        Console.WriteLine("\n--- Test: Async Phase 1 & Phase 2 (async/await + Task/ValueTask + Symmetric Transfer + TaskScope + Zero-Pin Win32 IOCP File & Socket) ---");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Net.Sockets;
            using System.Runtime;
            using System.Text;
            using System.Threading;
            using System.Threading.Channels;
            using System.Threading.Tasks;

            public sealed class AsyncResource : IAsyncDisposable
            {
                public bool Disposed;
                public async ValueTask DisposeAsync()
                {
                    await Task.Delay(5);
                    Disposed = true;
                }
            }

            public static class TestProgram
            {
                private static async ValueTask<int> SyncFastPathAsync(int x)
                {
                    return x * 2;
                }

                private static async Task<int> ComputeNestedAsync(int a, int b)
                {
                    await Task.Delay(10);
                    int r1 = await Task.Run(() => a * 10);
                    int r2 = await SyncFastPathAsync(b);
                    return r1 + r2;
                }

                private static async Task ThrowAsync()
                {
                    await Task.Delay(5);
                    throw new InvalidOperationException("async-boom");
                }

                private static async Task<bool> TestExceptionsAndCancelAsync()
                {
                    bool caught = false;
                    bool finallyRan = false;
                    try
                    {
                        await ThrowAsync();
                    }
                    catch (InvalidOperationException ex)
                    {
                        caught = ex.Message == "async-boom";
                    }
                    finally
                    {
                        finallyRan = true;
                    }

                    using var cts = new CancellationTokenSource();
                    Task delayed = Task.Delay(5000, cts.Token);
                    cts.Cancel();
                    bool canceled = false;
                    try
                    {
                        await delayed;
                    }
                    catch (TaskCanceledException)
                    {
                        canceled = true;
                    }
                    return caught && finallyRan && canceled;
                }

                private static async Task<bool> TestSymmetricTransferAsync()
                {
                    // 2000 chained continuations via TaskCompletionSource + Task.Yield
                    int sum = 0;
                    for (int i = 0; i < 2000; i++)
                    {
                        var tcs = new TaskCompletionSource<int>();
                        tcs.SetResult(1);
                        sum += await tcs.Task;
                    }
                    return sum == 2000;
                }

                private static async Task<bool> TestWhenAllAndDisposeAsync()
                {
                    Task<int> t1 = ComputeNestedAsync(1, 2); // 14
                    Task<int> t2 = ComputeNestedAsync(3, 4); // 38
                    int[] arr = await Task.WhenAll(t1, t2);
                    bool whenAllOk = arr.Length == 2 && arr[0] == 14 && arr[1] == 38;

                    var res = new AsyncResource();
                    await using (res)
                    {
                        await Task.Yield();
                    }

                    int scopeCounter = 0;
                    using (var scope = new TaskScope())
                    {
                        scope.Run(_ => Interlocked.Increment(ref scopeCounter));
                        scope.Run(_ => Interlocked.Increment(ref scopeCounter));
                        scope.WaitAll();
                    }
                    return whenAllOk && res.Disposed && scopeCounter == 2;
                }

                private static async Task<bool> TestIocpAsyncFileAsync(string dir)
                {
                    string path = Path.Combine(dir, "异步IOCP_中文测试.txt");
                    string expected = "ILLVM Zero-Pin Win32 IOCP 异步文件读写测试!";
                    await File.WriteAllTextAsync(path, expected);
                    string actual = await File.ReadAllTextAsync(path);
                    File.Delete(path);
                    return actual == expected;
                }

                private static async Task<bool> TestIocpAsyncTcpAsync()
                {
                    int port = 18765;
                    using var listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();

                    Task<string> serverTask = Task.Run(async () =>
                    {
                        using TcpClient srv = await listener.AcceptTcpClientAsync();
                        NetworkStream ns = srv.GetStream();
                        byte[] buf = new byte[128];
                        int n = await ns.ReadAsync(buf, 0, buf.Length);
                        string msg = Encoding.UTF8.GetString(buf, 0, n);
                        byte[] reply = Encoding.UTF8.GetBytes("ECHO:" + msg);
                        await ns.WriteAsync(reply, 0, reply.Length);
                        return msg;
                    });

                    await Task.Delay(20);
                    string clientReply;
                    using (var client = new TcpClient())
                    {
                        await client.ConnectAsync(IPAddress.Loopback, port);
                        NetworkStream ns = client.GetStream();
                        byte[] sendBytes = Encoding.UTF8.GetBytes("你好IOCP");
                        await ns.WriteAsync(sendBytes, 0, sendBytes.Length);
                        byte[] recvBuf = new byte[128];
                        int n = await ns.ReadAsync(recvBuf, 0, recvBuf.Length);
                        clientReply = Encoding.UTF8.GetString(recvBuf, 0, n);
                    }

                    string srvGot = await serverTask;
                    listener.Stop();
                    return srvGot == "你好IOCP" && clientReply == "ECHO:你好IOCP";
                }

                private static async IAsyncEnumerable<int> GenerateAsync(int n)
                {
                    for (int i = 1; i <= n; i++)
                    {
                        await Task.Delay(2);
                        yield return i * 10;
                    }
                }

                private static async Task<bool> TestAsyncEnumerableAndChannelAsync()
                {
                    int sum1 = 0;
                    await foreach (int v in GenerateAsync(4))
                    {
                        sum1 += v; // 10+20+30+40 = 100
                    }

                    var ch = Channel.CreateUnbounded<int>();
                    Task producer = Task.Run(async () =>
                    {
                        for (int i = 1; i <= 5; i++)
                        {
                            await ch.Writer.WriteAsync(i);
                            await Task.Delay(2);
                        }
                        ch.Writer.Complete();
                    });

                    int sum2 = 0;
                    await foreach (int item in ch.Reader.ReadAllAsync())
                    {
                        sum2 += item; // 1+2+3+4+5 = 15
                    }
                    await producer;

                    bool contRan = false;
                    await Task.Delay(5).ContinueWith(_ => { contRan = true; });
                    return sum1 == 100 && sum2 == 15 && contRan;
                }

                private static async Task RunAllAsync(string dir)
                {
                    // Warm up ValueTask sync path & check 0 heap allocations
                    int warm = await SyncFastPathAsync(10);
                    long before = Arc.LiveObjectCount();
                    int fast = await SyncFastPathAsync(21);
                    long after = Arc.LiveObjectCount();
                    bool fastZeroAlloc = (warm == 20 && fast == 42 && (after - before == 0));

                    bool okEx = await TestExceptionsAndCancelAsync();
                    bool okSym = await TestSymmetricTransferAsync();
                    bool okAll = await TestWhenAllAndDisposeAsync();
                    bool okFile = await TestIocpAsyncFileAsync(dir);
                    bool okTcp = await TestIocpAsyncTcpAsync();
                    bool okStream = await TestAsyncEnumerableAndChannelAsync();
                    Console.WriteLine("ASYNC_P1P2=" + fastZeroAlloc.ToString() + "," + okEx.ToString() + "," + okSym.ToString() + "," + okAll.ToString() + "," + okFile.ToString() + "," + okTcp.ToString() + "," + okStream.ToString());
                }

                public static int Main(string[] args)
                {
                    Console.OutputEncoding = Encoding.UTF8;
                    RunAllAsync(args[0]).Wait();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_AsyncPhase12Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "AsyncPhase12Test", code);
        var exe = Path.Combine(dir, "AsyncPhase12Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("AsyncPhase12 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] AsyncPhase12Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rBytes, rErr) = RunProcessRaw(exe, $"\"{dir}\"", stdinBytes: null);
        string rOut = System.Text.Encoding.UTF8.GetString(rBytes);
        Assert("AsyncPhase12 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("AsyncPhase12 zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}");
        Assert("AsyncPhase12 ValueTask0Alloc + EH/Cancel + SymTransfer + WhenAll/Scope + IOCP File/TCP + IAsyncEnumerable/Channel",
            rOut.Contains("ASYNC_P1P2=True,True,True,True,True,True,True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
    }

    [IllvmTest("threading", Name = "WindowsRuntimeHardeningNoStarvation", Order = 260)]
    public static void RunWindowsRuntimeHardeningNoStarvationTest()
    {
        Console.WriteLine("\n[Test] Windows Runtime Hardening: CTS Unregister, Task.WaitAsync, Dynamic ThreadPool (>8), Pure Async Channel/SemaphoreSlim, IOCP FileStream/Socket, RWLock/Barrier/Timer, Process.WaitForExitAsync");

        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Diagnostics;
            using System.IO;
            using System.Net;
            using System.Net.Sockets;
            using System.Text;
            using System.Threading;
            using System.Threading.Channels;
            using System.Threading.Tasks;

            public static class Program
            {
                private static bool TestCtsUnregisterAndLinked()
                {
                    using var cts = new CancellationTokenSource();
                    int fired = 0;
                    for (int i = 0; i < 200; i++)
                    {
                        using var reg = cts.Token.Register(() => Interlocked.Increment(ref fired));
                    }
                    var keep = cts.Token.Register(() => Interlocked.Increment(ref fired));
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
                    bool linkedFired = false;
                    using var lreg = linked.Token.Register(() => linkedFired = true);
                    cts.Cancel();
                    keep.Dispose();
                    return fired == 1 && linked.IsCancellationRequested && linkedFired;
                }

                private static async Task<bool> TestTaskWaitAsync()
                {
                    bool timedOut = false;
                    try
                    {
                        await Task.Delay(5000).WaitAsync(TimeSpan.FromMilliseconds(25));
                    }
                    catch (TimeoutException)
                    {
                        timedOut = true;
                    }

                    bool canceled = false;
                    using var cts = new CancellationTokenSource(25);
                    try
                    {
                        await Task.Delay(5000).WaitAsync(cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        canceled = true;
                    }

                    var tcs = new TaskCompletionSource<int>();
                    _ = Task.Run(() => { Thread.Sleep(15); tcs.TrySetResult(99); });
                    int val = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(2));
                    return timedOut && canceled && val == 99;
                }

                private static async Task<bool> TestNoStarvationChannelAndSemaphore()
                {
                    // 24 idle channels + 24 semaphore waiters simultaneously (48 waiters > 8 threads!)
                    var channels = new Channel<int>[24];
                    var chTasks = new Task<int>[24];
                    for (int i = 0; i < 24; i++)
                    {
                        channels[i] = Channel.CreateUnbounded<int>();
                        var reader = channels[i].Reader;
                        chTasks[i] = Task.Run(async () => await reader.ReadAsync());
                    }

                    using var sem = new SemaphoreSlim(0, 24);
                    var semTasks = new Task<bool>[24];
                    for (int i = 0; i < 24; i++)
                        semTasks[i] = sem.WaitAsync(TimeSpan.FromSeconds(5));

                    await Task.Delay(20);
                    for (int i = 0; i < 24; i++)
                    {
                        channels[i].Writer.TryWrite(i + 1);
                        channels[i].Writer.Complete();
                    }
                    sem.Release(24);

                    int chSum = 0;
                    for (int i = 0; i < 24; i++) chSum += await chTasks[i];
                    bool allSem = true;
                    for (int i = 0; i < 24; i++) if (!await semTasks[i]) allSem = false;
                    return chSum == 300 && allSem;
                }

                private static async Task<bool> TestDynamicThreadPoolAndBarrier()
                {
                    // 12 concurrent tasks meeting at a Barrier(12): impossible on fixed 8-thread pool!
                    using var barrier = new Barrier(12);
                    int done = 0;
                    var tasks = new Task[12];
                    for (int i = 0; i < 12; i++)
                    {
                        tasks[i] = Task.Run(() =>
                        {
                            barrier.SignalAndWait(TimeSpan.FromSeconds(5));
                            Interlocked.Increment(ref done);
                        });
                    }
                    await Task.WhenAll(tasks);
                    return done == 12;
                }

                private static async Task<bool> TestIocpFileStreamAndSocket()
                {
                    string path = Path.Combine(Path.GetTempPath(), "illvm_hardening_fs_" + Environment.ProcessId + ".bin");
                    byte[] payload = Encoding.UTF8.GetBytes("ILLVM-IOCP-FileStream-Parity-1234567890");
                    try
                    {
                        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
                        {
                            if (!fs.IsAsync) return false;
                            await fs.WriteAsync((ReadOnlyMemory<byte>)payload);
                        }
                        byte[] readBuf = new byte[payload.Length];
                        int total = 0;
                        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true))
                        {
                            if (!fs.IsAsync) return false;
                            while (total < readBuf.Length)
                            {
                                int n = await fs.ReadAsync(readBuf.AsMemory(total));
                                if (n <= 0) break;
                                total += n;
                            }
                        }
                        if (total != payload.Length || Encoding.UTF8.GetString(readBuf) != Encoding.UTF8.GetString(payload))
                            return false;
                    }
                    finally
                    {
                        if (File.Exists(path)) File.Delete(path);
                    }

                    using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                    listener.Listen(4);
                    var ep = (IPEndPoint)listener.LocalEndPoint;

                    var acceptTask = listener.AcceptAsync();
                    using var client = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    await client.ConnectAsync(ep);
                    using var server = await acceptTask;

                    byte[] msg = Encoding.UTF8.GetBytes("PING_IOCP");
                    int sent = await client.SendAsync((ReadOnlyMemory<byte>)msg, SocketFlags.None);
                    byte[] rbuf = new byte[32];
                    int recvd = await server.ReceiveAsync(rbuf.AsMemory(), SocketFlags.None);
                    return sent == msg.Length && recvd == msg.Length && Encoding.UTF8.GetString(rbuf, 0, recvd) == "PING_IOCP";
                }

                private static async Task<bool> TestRwLockTimerAndProcessAsync()
                {
                    using var rw = new ReaderWriterLockSlim();
                    int shared = 0;
                    rw.EnterWriteLock();
                    shared = 42;
                    rw.ExitWriteLock();
                    rw.EnterReadLock();
                    int v = shared;
                    rw.ExitReadLock();

                    int timerTicks = 0;
                    using var tmr = new Timer(_ => Interlocked.Increment(ref timerTicks), null, 15, Timeout.Infinite);
                    using var pt = new PeriodicTimer(TimeSpan.FromMilliseconds(15));
                    bool ptOk = await pt.WaitForNextTickAsync();
                    await Task.Delay(30);

                    using var proc = new Process();
                    proc.StartInfo.FileName = "cmd.exe";
                    proc.StartInfo.Arguments = "/c exit 0";
                    proc.StartInfo.UseShellExecute = false;
                    proc.StartInfo.CreateNoWindow = true;
                    proc.Start();
                    await proc.WaitForExitAsync();
                    return v == 42 && ptOk && timerTicks >= 1 && proc.ExitCode == 0;
                }

                public static int Main()
                {
                    bool cts = TestCtsUnregisterAndLinked();
                    bool wa = TestTaskWaitAsync().GetAwaiter().GetResult();
                    bool ns = TestNoStarvationChannelAndSemaphore().GetAwaiter().GetResult();
                    bool tp = TestDynamicThreadPoolAndBarrier().GetAwaiter().GetResult();
                    bool io = TestIocpFileStreamAndSocket().GetAwaiter().GetResult();
                    bool rw = TestRwLockTimerAndProcessAsync().GetAwaiter().GetResult();
                    bool all = cts && wa && ns && tp && io && rw;
                    Console.WriteLine($"CTS={cts} WAITASYNC={wa} NOSTARVE={ns} DYNPOOL={tp} IOCP={io} RWPROC={rw}");
                    Console.WriteLine($"HARDENING_OK={all}");
                    return all ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("WindowsRuntimeHardening", "WinHardeningTest", code, "HARDENING_OK=True");
    }

    [IllvmTest("threading", Name = "WindowsParityDeepFixes", Order = 270)]
    public static void TestWindowsParityDeepFixes()
    {
        string code = """
            using System;
            using System.Collections.Concurrent;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Net.Sockets;
            using System.Text;
            using System.Threading;
            using System.Threading.Tasks;

            public sealed class MockAsyncHandler : HttpMessageHandler
            {
                public int AsyncCalls;
                protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                {
                    Interlocked.Increment(ref AsyncCalls);
                    var resp = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("ASYNC_HANDLER:" + request.RequestUri.AbsolutePath)
                    };
                    return Task.FromResult(resp);
                }
            }

            public class Program
            {
                private static readonly AsyncLocal<string> s_trace = new AsyncLocal<string>();

                static bool TestConvertAndDecimalPrecision()
                {
                    bool c1 = Math.Abs(Convert.ToDouble("3.14159") - 3.14159) < 1e-9;
                    bool c2 = Math.Abs(Convert.ToSingle("2.5") - 2.5f) < 1e-6f;
                    bool c3 = Convert.ToDecimal("12345678901234567890.1234") == 12345678901234567890.1234m;
                    bool c4 = Convert.ToDecimal(1.5d) == 1.5m && Convert.ToDecimal(2.25f) == 2.25m;
                    bool c5 = Convert.ToInt32(2.5m) == 2 && Convert.ToInt32(3.5m) == 4;
                    bool c6 = Convert.ToInt64(9007199254740993m) == 9007199254740993L;

                    decimal bigPos = 12345678901234567890.6789m;
                    decimal bigNeg = -12345678901234567890.125m;
                    bool d1 = decimal.Floor(bigPos) == 12345678901234567890m;
                    bool d2 = decimal.Ceiling(bigPos) == 12345678901234567891m;
                    bool d3 = decimal.Floor(bigNeg) == -12345678901234567891m;
                    bool d4 = decimal.Ceiling(bigNeg) == -12345678901234567890m;
                    bool d5 = decimal.Round(12345678901234567890.5m, MidpointRounding.ToEven) == 12345678901234567890m;
                    bool d6 = decimal.Round(12345678901234567890.5m, MidpointRounding.AwayFromZero) == 12345678901234567891m;
                    bool d7 = decimal.Round(bigPos, 2) == 12345678901234567890.68m;
                    return c1 && c2 && c3 && c4 && c5 && c6 && d1 && d2 && d3 && d4 && d5 && d6 && d7;
                }

                static async Task<bool> TestAsyncLocalFlow()
                {
                    s_trace.Value = "TRACE-ROOT";
                    await Task.Delay(15);
                    string afterAwait = s_trace.Value;

                    string inTaskRun = await Task.Run(async () =>
                    {
                        string inherited = s_trace.Value;
                        s_trace.Value = "TRACE-CHILD";
                        await Task.Delay(10);
                        return inherited + "|" + s_trace.Value;
                    });
                    string afterChild = s_trace.Value;

                    var tpTcs = new TaskCompletionSource<string>();
                    ThreadPool.QueueUserWorkItem(_ => tpTcs.TrySetResult(s_trace.Value));
                    string inTp = await tpTcs.Task;

                    var unsafeTcs = new TaskCompletionSource<string>();
                    ThreadPool.UnsafeQueueUserWorkItem(_ => unsafeTcs.TrySetResult(s_trace.Value ?? "NULL"), null);
                    string inUnsafeTp = await unsafeTcs.Task;

                    string inThread = null;
                    var th = new Thread(() => { inThread = s_trace.Value; });
                    th.Start();
                    th.Join();

                    s_trace.Value = null;
                    return afterAwait == "TRACE-ROOT"
                        && inTaskRun == "TRACE-ROOT|TRACE-CHILD"
                        && afterChild == "TRACE-ROOT"
                        && inTp == "TRACE-ROOT"
                        && inUnsafeTp == "NULL"
                        && inThread == "TRACE-ROOT";
                }

                static async Task<bool> TestIocpAcceptConnectAndStreamReader()
                {
                    using var listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    var ep = (IPEndPoint)listener.LocalEndpoint;
                    if (ep.Port <= 0) return false;

                    Task<TcpClient> acceptTask = listener.AcceptTcpClientAsync();
                    using var client = new TcpClient();
                    await client.ConnectAsync(ep);
                    using TcpClient server = await acceptTask;

                    using NetworkStream clientStream = client.GetStream();
                    using NetworkStream serverStream = server.GetStream();

                    byte[] msg = Encoding.UTF8.GetBytes("LINE-ONE\r\nLINE-TWO\nEND");
                    await clientStream.WriteAsync(new ReadOnlyMemory<byte>(msg));
                    client.Client.Shutdown(SocketShutdown.Send);

                    using var reader = new StreamReader(serverStream, Encoding.UTF8, false, 64, leaveOpen: true);
                    string l1 = await reader.ReadLineAsync();
                    string l2 = await reader.ReadLineAsync();
                    string rest = await reader.ReadToEndAsync();
                    listener.Stop();
                    return l1 == "LINE-ONE" && l2 == "LINE-TWO" && rest == "END";
                }

                static async Task<bool> TestHttpClientCustomAsyncHandler()
                {
                    var handler = new MockAsyncHandler();
                    using var http = new HttpClient(handler);
                    string s = await http.GetStringAsync("http://localhost/ping");
                    byte[] b = await http.GetByteArrayAsync("http://localhost/bytes");
                    return handler.AsyncCalls == 2
                        && s == "ASYNC_HANDLER:/ping"
                        && Encoding.UTF8.GetString(b) == "ASYNC_HANDLER:/bytes";
                }

                static bool TestBlockingCollectionAnyAndLock()
                {
                    using var b1 = new BlockingCollection<int>(1);
                    using var b2 = new BlockingCollection<int>(1);
                    var arr = new BlockingCollection<int>[] { b1, b2 };

                    Task.Run(() =>
                    {
                        Thread.Sleep(25);
                        b2.Add(777);
                    });

                    int idx = BlockingCollection<int>.TryTakeFromAny(arr, out int val, 2000);
                    bool bcOk = idx == 1 && val == 777;

                    var lk = new Lock();
                    bool lockTimeoutOk = false;
                    lk.Enter();
                    var t = Task.Run(() =>
                    {
                        bool acquired = lk.TryEnter(20);
                        lockTimeoutOk = !acquired;
                    });
                    t.Wait();
                    lk.Exit();
                    return bcOk && lockTimeoutOk;
                }

                static async Task<bool> TestHttpClientIocpLoopback()
                {
                    using var listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    int port = ((IPEndPoint)listener.LocalEndpoint).Port;

                    Task serverTask = Task.Run(async () =>
                    {
                        using TcpClient srv = await listener.AcceptTcpClientAsync();
                        using NetworkStream ns = srv.GetStream();
                        byte[] rbuf = new byte[1024];
                        await ns.ReadAsync(rbuf, 0, rbuf.Length);
                        byte[] resp = Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 9\r\nConnection: close\r\n\r\nIOCP_HTTP");
                        await ns.WriteAsync(new ReadOnlyMemory<byte>(resp));
                    });

                    using var http = new HttpClient();
                    string body = await http.GetStringAsync($"http://127.0.0.1:{port}/hello");
                    await serverTask;
                    listener.Stop();
                    return body == "IOCP_HTTP";
                }

                static async Task<bool> TestUdpIocpAsync()
                {
                    using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                    var recvEp = (IPEndPoint)receiver.Client.LocalEndPoint;
                    using var sender = new UdpClient();

                    Task<UdpReceiveResult> recvTask = receiver.ReceiveAsync();
                    byte[] payload = Encoding.UTF8.GetBytes("UDP_IOCP_OK");
                    int sent = await sender.SendAsync(payload, payload.Length, recvEp);
                    UdpReceiveResult res = await recvTask;
                    return sent == payload.Length
                        && Encoding.UTF8.GetString(res.Buffer) == "UDP_IOCP_OK"
                        && res.RemoteEndPoint.Port > 0;
                }

                static async Task<bool> TestProcessOverlappedPipeAsync()
                {
                    using var p1 = new System.Diagnostics.Process();
                    p1.StartInfo.FileName = "cmd.exe";
                    p1.StartInfo.Arguments = "/c echo PIPE_A & echo PIPE_B";
                    p1.StartInfo.UseShellExecute = false;
                    p1.StartInfo.RedirectStandardOutput = true;
                    p1.StartInfo.CreateNoWindow = true;

                    var lines = new System.Collections.Generic.List<string>();
                    var eofTcs = new TaskCompletionSource<bool>();
                    p1.OutputDataReceived += (s, e) =>
                    {
                        if (e.Data == null) eofTcs.TrySetResult(true);
                        else lines.Add(e.Data.Trim());
                    };
                    p1.Start();
                    p1.BeginOutputReadLine();
                    await eofTcs.Task;
                    await p1.WaitForExitAsync();

                    using var p2 = new System.Diagnostics.Process();
                    p2.StartInfo.FileName = "cmd.exe";
                    p2.StartInfo.Arguments = "/c echo ASYNC_READ_ALL";
                    p2.StartInfo.UseShellExecute = false;
                    p2.StartInfo.RedirectStandardOutput = true;
                    p2.StartInfo.CreateNoWindow = true;
                    p2.Start();
                    var (stdout, _) = await p2.ReadAllTextAsync();

                    return lines.Count >= 2 && lines[0] == "PIPE_A" && lines[1] == "PIPE_B"
                        && stdout.Trim() == "ASYNC_READ_ALL";
                }

                public static int Main()
                {
                    bool dec = TestConvertAndDecimalPrecision();
                    bool al = TestAsyncLocalFlow().GetAwaiter().GetResult();
                    bool io = TestIocpAcceptConnectAndStreamReader().GetAwaiter().GetResult();
                    bool http = TestHttpClientCustomAsyncHandler().GetAwaiter().GetResult();
                    bool httpIocp = TestHttpClientIocpLoopback().GetAwaiter().GetResult();
                    bool udp = TestUdpIocpAsync().GetAwaiter().GetResult();
                    bool proc = TestProcessOverlappedPipeAsync().GetAwaiter().GetResult();
                    bool bc = TestBlockingCollectionAnyAndLock();
                    bool all = dec && al && io && http && httpIocp && udp && proc && bc;
                    Console.WriteLine($"DEC={dec} AL={al} TCP={io} HTTP={http} HTTP_IOCP={httpIocp} UDP={udp} PROC={proc} BC={bc}");
                    Console.WriteLine($"DEEP_FIXES_OK={all}");
                    return all ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("WindowsParityDeepFixes", "WinDeepFixesTest", code, "DEEP_FIXES_OK=True");
    }

}
