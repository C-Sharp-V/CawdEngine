namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CSharpV.Cawd.Translation;

/// <summary>
/// Writes the Dafny files of a translation to a run directory.
/// </summary>
internal static class DafnyFileWriter
{
    /// <summary>
    /// The name of the response file that lists the Dafny files.
    /// </summary>
    public const string ResponseFileName = "files.rsp";

    /// <summary>
    /// Creates the run directory, and writes the Dafny files and the response file there.
    /// </summary>
    /// <param name="runDirectory">The run directory.</param>
    /// <param name="files">The Dafny files.</param>
    /// <param name="monitor">The heartbeat of the verification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="message">The message of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the files were written; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The verification is cancelled.</exception>
    public static bool TryWrite(string runDirectory, ImmutableArray<DafnyFile> files, HeartbeatMonitor monitor, CancellationToken cancellationToken, out string message)
    {
        try
        {
            _ = Directory.CreateDirectory(runDirectory);

            foreach (DafnyFile Item in files)
            {
                File.WriteAllText(Path.Combine(runDirectory, Item.Name), Item.Content, Utf8NoBom);
                monitor.Beat();
                cancellationToken.ThrowIfCancellationRequested();
            }

            File.WriteAllText(Path.Combine(runDirectory, ResponseFileName), GetResponseFileContent(files), Utf8NoBom);
        }
        catch (Exception args) when (args is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            message = $"The Dafny files could not be written: {Reasons.FromException(args)}.";
            return false;
        }

        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the content of the response file: the names of the files, one per line, each between double quotes.
    /// </summary>
    /// <param name="files">The Dafny files.</param>
    /// <returns>The content.</returns>
    public static string GetResponseFileContent(ImmutableArray<DafnyFile> files)
        => string.Concat(files.Select(file => $"\"{file.Name}\"{Environment.NewLine}"));

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
}
