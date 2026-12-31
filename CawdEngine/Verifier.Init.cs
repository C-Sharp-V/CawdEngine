namespace CSharpV.Cawd.Engine;

using System;
using System.IO;
using System.Threading;
using CSharpV.StrykerTools;

/// <summary>
/// Verifies a C# code base: translates it to Dafny, runs the Dafny verifier and maps the errors it reports to the C# source.
/// </summary>
/// <param name="options">The options of the verifier.</param>
public sealed partial class Verifier(VerifierOptions options)
{
    /// <summary>
    /// The name of the default working directory, in the temporary directory.
    /// </summary>
    internal const string DefaultWorkingDirectoryName = "CSharpV.Cawd.Engine";

    /// <summary>
    /// Gets the working directory of the verifications.
    /// </summary>
    internal string WorkingDirectory
        => Options.WorkingDirectory.Length > 0
            ? Options.WorkingDirectory
            : Path.Combine(Path.GetTempPath(), DefaultWorkingDirectoryName);

    private bool TryGetDafnyPath(CancellationToken cancellationToken, out string path, out string message)
    {
        lock (DafnyLock)
        {
            if (DafnyPath.Length == 0)
            {
                if (!DafnyLocator.TryLocate(Options.DafnyPath, cancellationToken, out string LocatedPath, out message))
                {
                    path = Always.EmptyString;
                    return false;
                }

                DafnyPath = LocatedPath;
            }

            path = DafnyPath;
            message = Always.EmptyString;
            return true;
        }
    }

    private bool TryGetFrameworkLibraryPath(out string path, out string message)
    {
        lock (FrameworkLock)
        {
            if (FrameworkLibraryPath.Length == 0)
            {
                if (!FrameworkLibrary.TryWrite(WorkingDirectory, out string WrittenPath, out message))
                {
                    path = Always.EmptyString;
                    return false;
                }

                FrameworkLibraryPath = WrittenPath;
            }

            path = FrameworkLibraryPath;
            message = Always.EmptyString;
            return true;
        }
    }

    private readonly VerifierOptions Options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly Lock DafnyLock = new();
    private readonly Lock FrameworkLock = new();
    private readonly MetadataReferenceCache ReferenceCache = new();
    private string DafnyPath = string.Empty;
    private string FrameworkLibraryPath = string.Empty;
}
