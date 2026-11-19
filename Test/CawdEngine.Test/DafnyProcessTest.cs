namespace CSharpV.Cawd.Engine.Test;

using System;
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
}
