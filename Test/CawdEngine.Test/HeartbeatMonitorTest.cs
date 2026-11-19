namespace CSharpV.Cawd.Engine.Test;

using System;
using NUnit.Framework;

[TestFixture]
internal class HeartbeatMonitorTest
{
    [Test]
    public void TestBeat()
    {
        int CallCount = 0;
        HeartbeatMonitor Monitor = new(() => CallCount++);

        Monitor.Beat();
        bool IsBeating = Monitor.TryBeat();
        Monitor.ThrowIfFailed();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(CallCount, Is.EqualTo(2));
        Assert.That(IsBeating, Is.True);
        Assert.That(Monitor.HasFailed, Is.False);
    }

    [Test]
    public void TestFailure()
    {
        InvalidOperationException Expected = new("Stop.");
        int CallCount = 0;
        HeartbeatMonitor Monitor = new(() => { CallCount++; throw Expected; });

        Assert.That(Monitor.Beat, Throws.Exception.SameAs(Expected));

        bool IsBeating = Monitor.TryBeat();
        Monitor.Beat();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBeating, Is.False);
        Assert.That(CallCount, Is.EqualTo(1), "The callback is not called again after it threw.");
        Assert.That(Monitor.HasFailed, Is.True);
        Assert.That(Monitor.ThrowIfFailed, Throws.Exception.SameAs(Expected));
    }

    [Test]
    public void TestTryBeatFailure()
    {
        HeartbeatMonitor Monitor = new(() => throw new OperationCanceledException());

        bool IsBeating = Monitor.TryBeat();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBeating, Is.False);
        Assert.That(Monitor.ThrowIfFailed, Throws.InstanceOf<OperationCanceledException>());
    }
}
