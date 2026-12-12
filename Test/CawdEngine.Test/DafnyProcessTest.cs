namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NUnit.Framework;

[TestFixture]
internal class DafnyProcessTest
{
    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestOutput()
    {
        using DafnyProcess Process = new("cmd.exe", ["/c", "echo out& echo err 1>&2& exit /b 3"], WorkingDirectory);

        bool IsStarted = Process.TryStart(out string Reason);
        bool HasExited = Process.WaitForExit(Timeout.InfiniteTimeSpan, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsStarted, Is.True, Reason);
        Assert.That(Reason, Is.Empty);
        Assert.That(HasExited, Is.True);
        Assert.That(Process.ExitCode, Is.EqualTo(3));
        Assert.That(Process.OutputLines, Is.EqualTo(["out"]));
        Assert.That(Process.ErrorLines, Is.EqualTo(["err "]));
    }

    [Test]
    public void TestKillAfterExit()
    {
        using DafnyProcess Process = new("cmd.exe", ["/c", "exit /b 0"], WorkingDirectory);

        _ = Process.TryStart(out _);
        _ = Process.WaitForExit(Timeout.InfiniteTimeSpan, CancellationToken.None);

        Assert.That(Process.Kill, Throws.Nothing, "Killing a process that has already exited does nothing.");
    }

    [Test]
    public void TestDispose()
    {
        using DafnyProcess Process = new("cmd.exe", ["/c", "exit /b 0"], WorkingDirectory);

        _ = Process.TryStart(out _);
        _ = Process.WaitForExit(Timeout.InfiniteTimeSpan, CancellationToken.None);
        Action Dispose = Process.Dispose;
        Dispose();

        Assert.That(() => Process.ExitCode, Throws.InvalidOperationException, "The process is released.");
    }

    [Test]
    public void TestNotStarted()
    {
        using DafnyProcess Process = new(Path.Combine(WorkingDirectory, "missing.exe"), [], WorkingDirectory);

        bool IsStarted = Process.TryStart(out string Reason);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsStarted, Is.False);
        Assert.That(Reason, Is.Not.Empty);
        Assert.That(Reason, Does.Not.EndWith("."));
    }

    [Test]
    public void TestRunNotStarted()
    {
        bool IsRun = DafnyRunner.TryRun(Path.Combine(WorkingDirectory, "missing.exe"), [], WorkingDirectory, new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out DafnyRunOutput? Output, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsRun, Is.False);
        Assert.That(Output, Is.Null);
        Assert.That(Message, Does.StartWith("Dafny could not be started: "));
        Assert.That(Message, Does.EndWith("."));
    }

    [Test]
    public void TestRun()
    {
        bool IsRun = DafnyRunner.TryRun("cmd.exe", ["/c", "echo out& exit /b 3"], WorkingDirectory, new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out DafnyRunOutput? Output, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsRun, Is.True, Message);
        Assert.That(Message, Is.Empty);
        Assert.That(Output?.ExitCode, Is.EqualTo(3));
        Assert.That(Output?.OutputLines, Is.EqualTo(["out"]));
    }

    [Test]
    public void TestRunWaitsForHeartbeat()
    {
        int StartedCount = 0;
        int FinishedCount = 0;

        // The process runs for 2 seconds. The first heartbeat starts after 1 second and is still running when the process exits.
        void Heartbeat()
        {
            if (++StartedCount == 1)
                Thread.Sleep(TimeSpan.FromSeconds(3));

            FinishedCount++;
        }

        _ = DafnyRunner.TryRun("cmd.exe", ["/c", "ping -n 3 127.0.0.1 > nul"], WorkingDirectory, new HeartbeatMonitor(Heartbeat), CancellationToken.None, out _, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(StartedCount, Is.GreaterThan(0));
        Assert.That(FinishedCount, Is.EqualTo(StartedCount), "No heartbeat is running after the method returns.");
    }

    [Test]
    public void TestHeartbeatFailureKillsProcess()
    {
        InvalidOperationException Expected = new("Stop.");
        Stopwatch Watch = Stopwatch.StartNew();

        Assert.That(() => DafnyRunner.TryRun("cmd.exe", ["/c", "ping -n 30 127.0.0.1 > nul"], WorkingDirectory, new HeartbeatMonitor(() => throw Expected), CancellationToken.None, out _, out _), Throws.Exception.SameAs(Expected));
        Assert.That(Watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(15)), "The process is killed.");
    }
}
