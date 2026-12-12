namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Represents a running Dafny process, whose standard output and standard error are read asynchronously.
/// </summary>
internal sealed class DafnyProcess : IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DafnyProcess"/> class.
    /// </summary>
    /// <param name="fileName">The path of the Dafny executable.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="workingDirectory">The working directory, or an empty string for the current directory.</param>
    public DafnyProcess(string fileName, IEnumerable<string> arguments, string workingDirectory)
    {
        ProcessStartInfo StartInfo = new(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,

            // Stryker disable once Boolean : the only effect is that no console window is shown.
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = workingDirectory,
        };

        foreach (string Argument in arguments)
            StartInfo.ArgumentList.Add(Argument);

        Process = new Process { StartInfo = StartInfo };
        Process.OutputDataReceived += OnOutputDataReceived;
        Process.ErrorDataReceived += OnErrorDataReceived;
    }

    /// <summary>
    /// Starts the process.
    /// </summary>
    /// <param name="reason">The reason of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the process was started; otherwise, <see langword="false"/>.</returns>
    public bool TryStart(out string reason)
    {
        try
        {
            _ = Process.Start();
        }
        catch (Exception args)
        {
            reason = Reasons.FromException(args);
            return false;
        }

        Process.BeginOutputReadLine();
        Process.BeginErrorReadLine();

        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the exit code of the process, once it has exited.
    /// </summary>
    public int ExitCode => Process.ExitCode;

    /// <summary>
    /// Gets the lines written to the standard output so far.
    /// </summary>
    public ImmutableArray<string> OutputLines
    {
        get
        {
            lock (LineLock)
                return [.. OutputLineList];
        }
    }

    /// <summary>
    /// Gets the lines written to the standard error so far.
    /// </summary>
    public ImmutableArray<string> ErrorLines
    {
        get
        {
            lock (LineLock)
                return [.. ErrorLineList];
        }
    }

    /// <summary>
    /// Waits until the process exits and its output is read, the timeout elapses, or the token is cancelled.
    /// </summary>
    /// <param name="timeout">The timeout, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><see langword="true"/> if the process has exited; otherwise, <see langword="false"/>.</returns>
    public bool WaitForExit(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            Task ExitTask = Process.WaitForExitAsync(cancellationToken);
            return ExitTask.Wait(timeout, CancellationToken.None);
        }
        catch (AggregateException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>
    /// Kills the process and all its child processes, and waits for the process to exit. Nothing is done if the process has already exited.
    /// </summary>
    public void Kill()
    {
        Process.Kill(entireProcessTree: true);

        // Stryker disable once Statement : a killed process usually exits before a test can observe that it is still running.
        Process.WaitForExit();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // Stryker disable once Assignment : no line is received once the process is disposed.
        Process.OutputDataReceived -= OnOutputDataReceived;

        // Stryker disable once Assignment : no line is received once the process is disposed.
        Process.ErrorDataReceived -= OnErrorDataReceived;

        Process.Dispose();
    }

    private void OnOutputDataReceived(object sender, DataReceivedEventArgs args)
    {
        if (args.Data is string Line)
        {
            lock (LineLock)
                OutputLineList.Add(Line);
        }
    }

    private void OnErrorDataReceived(object sender, DataReceivedEventArgs args)
    {
        if (args.Data is string Line)
        {
            lock (LineLock)
                ErrorLineList.Add(Line);
        }
    }

    private readonly Process Process;
    private readonly Lock LineLock = new();
    private readonly List<string> OutputLineList = [];
    private readonly List<string> ErrorLineList = [];
}
