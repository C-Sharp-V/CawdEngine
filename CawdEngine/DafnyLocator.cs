namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using CSharpV.StrykerTools;

/// <summary>
/// Locates Dafny and checks its version.
/// </summary>
internal static class DafnyLocator
{
    /// <summary>
    /// The message of a failure when Dafny is not found.
    /// </summary>
    public const string NotFoundMessage = "Dafny was not found. Install Dafny 4.11, for example with 'dotnet tool install --global dafny --version 4.11.0'.";

    /// <summary>
    /// The message of a failure when the version of Dafny can't be determined.
    /// </summary>
    public const string UnknownVersionMessage = "The version of Dafny could not be determined.";

    /// <summary>
    /// The time Dafny is given to report its version.
    /// </summary>
    public static readonly TimeSpan VersionTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Locates Dafny and checks that its version is compatible.
    /// </summary>
    /// <param name="dafnyPath">The path of Dafny given in the options, or an empty string to search for it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="path">The path of Dafny, if successful.</param>
    /// <param name="message">The message of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if a compatible Dafny was found; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The token is cancelled.</exception>
    public static bool TryLocate(string dafnyPath, CancellationToken cancellationToken, out string path, out string message)
    {
        if (!TryFind(dafnyPath, Environment.GetEnvironmentVariable("PATH"), GetExecutableName(OperatingSystem.IsWindows()), out path))
        {
            message = NotFoundMessage;
            return false;
        }

        return TryCheckVersion(path, VersionTimeout, cancellationToken, out message);
    }

    /// <summary>
    /// Finds the path of Dafny.
    /// </summary>
    /// <param name="dafnyPath">The path of Dafny given in the options, or an empty string to search for it.</param>
    /// <param name="pathVariable">The value of the <c>PATH</c> environment variable.</param>
    /// <param name="executableName">The file name of Dafny.</param>
    /// <param name="path">The path of Dafny, if found.</param>
    /// <returns><see langword="true"/> if Dafny was found; otherwise, <see langword="false"/>.</returns>
    public static bool TryFind(string dafnyPath, string? pathVariable, string executableName, out string path)
    {
        if (dafnyPath.Length > 0)
        {
            path = dafnyPath;
            return File.Exists(dafnyPath);
        }

        string[] DirectoryList = (pathVariable ?? Always.EmptyString).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (string Folder in DirectoryList)
        {
            string Candidate = Path.Combine(Folder.Trim('"'), executableName);

            if (File.Exists(Candidate))
            {
                path = Candidate;
                return true;
            }
        }

        path = string.Empty;
        return false;
    }

    /// <summary>
    /// Gets the file name of the Dafny executable.
    /// </summary>
    /// <param name="isWindows"><see langword="true"/> if the system is Windows.</param>
    /// <returns>The file name.</returns>
    public static string GetExecutableName(bool isWindows)
        => isWindows ? "dafny.exe" : "dafny";

    /// <summary>
    /// Parses the first line written by <c>dafny --version</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="version">The version, if successful.</param>
    /// <returns><see langword="true"/> if the version was parsed; otherwise, <see langword="false"/>.</returns>
    public static bool TryParseVersion(string line, out Version version)
    {
        int PlusIndex = line.IndexOf('+', StringComparison.Ordinal);
        string VersionText = PlusIndex >= 0 ? line[..PlusIndex] : line;

        if (Version.TryParse(VersionText.Trim(), out Version? Parsed))
        {
            version = Parsed;
            return true;
        }

        version = new(0, 0);
        return false;
    }

    /// <summary>
    /// Checks whether a version of Dafny is compatible with the translation.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> if the version is 4.11; otherwise, <see langword="false"/>.</returns>
    public static bool IsCompatible(Version version)
        => version.Major == 4 && version.Minor == 11;

    /// <summary>
    /// Runs <c>dafny --version</c> and checks that the version is compatible.
    /// </summary>
    /// <param name="path">The path of Dafny.</param>
    /// <param name="timeout">The time Dafny is given to report its version.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="message">The message of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the version is compatible; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The token is cancelled.</exception>
    internal static bool TryCheckVersion(string path, TimeSpan timeout, CancellationToken cancellationToken, out string message)
    {
        using DafnyProcess VersionProcess = new(path, ["--version"], string.Empty);

        if (!VersionProcess.TryStart(out string Reason))
        {
            message = $"Dafny could not be started: {Reason}.";
            return false;
        }

        if (!VersionProcess.WaitForExit(timeout, cancellationToken))
        {
            VersionProcess.Kill();
            cancellationToken.ThrowIfCancellationRequested();
            message = UnknownVersionMessage;
            return false;
        }

        return TryCheckVersionOutput(VersionProcess.OutputLines, out message);
    }

    private static bool TryCheckVersionOutput(ImmutableArray<string> outputLines, out string message)
    {
        if (outputLines.IsEmpty || !TryParseVersion(outputLines[0], out Version DafnyVersion))
        {
            message = UnknownVersionMessage;
            return false;
        }

        if (!IsCompatible(DafnyVersion))
        {
            message = $"Dafny version {DafnyVersion} is not supported: install Dafny 4.11.";
            return false;
        }

        message = string.Empty;
        return true;
    }
}
