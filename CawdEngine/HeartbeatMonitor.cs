namespace CSharpV.Cawd.Engine;

using System;
using System.Runtime.ExceptionServices;
using System.Threading;

/// <summary>
/// Calls the heartbeat callback of a verification, never concurrently with itself, and never again after it threw.
/// </summary>
/// <param name="heartbeat">The callback.</param>
internal sealed class HeartbeatMonitor(Action heartbeat)
{
    /// <summary>
    /// Gets a value indicating whether the callback has thrown an exception.
    /// </summary>
    public bool HasFailed
    {
        get
        {
            lock (CallLock)
                return Failure is not null;
        }
    }

    /// <summary>
    /// Calls the callback, unless it has already thrown an exception.
    /// </summary>
    /// <exception cref="Exception">The exception thrown by the callback, unchanged.</exception>
    public void Beat()
    {
        lock (CallLock)
        {
            if (Failure is not null)
                return;

            try
            {
                heartbeat();
            }
            catch (Exception args)
            {
                Failure = ExceptionDispatchInfo.Capture(args);
                throw;
            }
        }
    }

    /// <summary>
    /// Calls the callback, unless it has already thrown an exception, and keeps the exception it throws.
    /// </summary>
    /// <returns><see langword="true"/> if the callback has never thrown an exception; otherwise, <see langword="false"/>.</returns>
    public bool TryBeat()
    {
        try
        {
            Beat();
        }
        catch (Exception)
        {
            return false;
        }

        return !HasFailed;
    }

    /// <summary>
    /// Throws the exception that the callback has thrown, if any, with its original stack trace.
    /// </summary>
    /// <exception cref="Exception">The exception thrown by the callback.</exception>
    public void ThrowIfFailed()
    {
        ExceptionDispatchInfo? Kept;

        lock (CallLock)
            Kept = Failure;

        Kept?.Throw();
    }

    private readonly Lock CallLock = new();
    private ExceptionDispatchInfo? Failure;
}
