namespace CSharpV.Cawd.Engine;

using System;
using System.Threading;

/// <summary>
/// Calls a callback at a regular interval until the timer is disposed. The callback is not running, and is not called again, once <see cref="Dispose"/> returns.
/// </summary>
/// <param name="callback">The callback.</param>
/// <param name="interval">The interval between two calls, and before the first one.</param>
internal sealed class HeartbeatTimer(Action callback, TimeSpan interval) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose()
        => Timer.DisposeAsync().AsTask().GetAwaiter().GetResult();

    private readonly Timer Timer = new(_ => callback(), state: null, interval, interval);
}
