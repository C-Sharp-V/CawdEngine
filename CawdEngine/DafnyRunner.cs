namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading;

/// <summary>
/// Runs Dafny on the files of a run directory.
/// </summary>
internal static class DafnyRunner
{
    /// <summary>
    /// The interval between two calls of the heartbeat while Dafny runs.
    /// </summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Runs Dafny until it exits, or until the verification is cancelled, in which case Dafny is killed.
    /// </summary>
    /// <param name="dafnyPath">The path of Dafny.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="runDirectory">The run directory.</param>
    /// <param name="monitor">The heartbeat of the verification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="output">The outcome of the run, if Dafny was started.</param>
    /// <param name="message">The message of the failure, if Dafny could not be started.</param>
    /// <returns><see langword="true"/> if Dafny was started and exited; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The verification is cancelled.</exception>
    /// <exception cref="Exception">The exception thrown by the heartbeat callback.</exception>
    public static bool TryRun(string dafnyPath,
                              IEnumerable<string> arguments,
                              string runDirectory,
                              HeartbeatMonitor monitor,
                              CancellationToken cancellationToken,
                              [NotNullWhen(true)] out DafnyRunOutput? output,
                              out string message)
    {
        output = null;

        using DafnyProcess Process = new(dafnyPath, arguments, runDirectory);

        if (!Process.TryStart(out string Reason))
        {
            message = $"Dafny could not be started: {Reason}.";
            return false;
        }

        using CancellationTokenSource LinkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        WaitWithHeartbeat(Process, monitor, LinkedSource);

        monitor.ThrowIfFailed();
        cancellationToken.ThrowIfCancellationRequested();

        output = new DafnyRunOutput(Process.ExitCode, Process.OutputLines, Process.ErrorLines);
        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the arguments of Dafny.
    /// </summary>
    /// <param name="libraryPath">The full path of the framework library.</param>
    /// <param name="options">The options of the verifier.</param>
    /// <returns>The arguments.</returns>
    public static List<string> GetArguments(string libraryPath, VerifierOptions options)
    {
        List<string> ArgumentList = ["verify", "--type-system-refresh", "--library", libraryPath, "--json-output", "--show-snippets:false"];

        if (options.Cores > 0)
            ArgumentList.AddRange(["--cores", options.Cores.ToString(CultureInfo.InvariantCulture)]);

        if (options.VerificationTimeLimit > 0)
            ArgumentList.AddRange(["--verification-time-limit", options.VerificationTimeLimit.ToString(CultureInfo.InvariantCulture)]);

        ArgumentList.Add($"@{DafnyFileWriter.ResponseFileName}");
        return ArgumentList;
    }

    private static void WaitWithHeartbeat(DafnyProcess process, HeartbeatMonitor monitor, CancellationTokenSource linkedSource)
    {
        using Timer HeartbeatTimer = new(_ => OnHeartbeatTimer(monitor, linkedSource), state: null, HeartbeatInterval, HeartbeatInterval);

        try
        {
            if (!process.WaitForExit(Timeout.InfiniteTimeSpan, linkedSource.Token))
                process.Kill();
        }

        // Stryker disable once Block,Statement : the caller then waits for a running heartbeat anyway, and a test cannot reliably observe one that is queued.
        finally
        {
            StopTimer(HeartbeatTimer);
        }
    }

    private static void OnHeartbeatTimer(HeartbeatMonitor monitor, CancellationTokenSource linkedSource)
    {
        if (!monitor.TryBeat())
            linkedSource.Cancel();
    }

    private static void StopTimer(Timer timer)
    {
        using ManualResetEvent Stopped = new(initialState: false);

        if (timer.Dispose(Stopped))
            _ = Stopped.WaitOne();
    }
}
