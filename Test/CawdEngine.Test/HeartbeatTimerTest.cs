namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal class HeartbeatTimerTest
{
    [Test]
    public void TestDisposeWaitsForRunningCallback()
    {
        using ManualResetEventSlim Started = new();
        using ManualResetEventSlim Released = new();
        using HeartbeatTimer Timer = new(() => RunCallback(Started, Released), TimeSpan.FromMilliseconds(50));

        bool HasStarted = Started.Wait(MaxWait);
        Task DisposeTask = Task.Run(Timer.Dispose);
        bool HasStoppedEarly = DisposeTask.Wait(TimeSpan.FromMilliseconds(300));
        Released.Set();
        bool HasStopped = DisposeTask.Wait(MaxWait);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(HasStarted, Is.True);
        Assert.That(HasStoppedEarly, Is.False);
        Assert.That(HasStopped, Is.True);
    }

    private static void RunCallback(ManualResetEventSlim started, ManualResetEventSlim released)
    {
        started.Set();
        released.Wait();
    }

    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(30);
}
