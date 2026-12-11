namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using CSharpV.Cawd.Interface;

/// <summary>
/// Verifies a successful translation with Dafny.
/// </summary>
public sealed partial class Verifier
{
    /// <summary>
    /// The exit code of Dafny when the program was verified and no error was found.
    /// </summary>
    internal const int VerifiedExitCode = 0;

    /// <summary>
    /// The exit code of Dafny when the program was verified and errors were found.
    /// </summary>
    internal const int VerificationErrorsExitCode = 4;

    /// <summary>
    /// Interprets the outcome of a run of Dafny.
    /// </summary>
    /// <param name="compilationId">The compilation ID.</param>
    /// <param name="run">The values of the verification.</param>
    /// <param name="output">The outcome of the run.</param>
    /// <returns>The result of the verification.</returns>
    internal static VerificationResult Interpret(long compilationId, VerificationRun run, DafnyRunOutput output)
    {
        ImmutableArray<DafnyDiagnostic> Diagnostics = DafnyOutputReader.ReadDiagnostics(output.OutputLines);

        if (output.ExitCode == VerifiedExitCode)
            return CreateVerifiedResult(compilationId, VerificationStatus.Verified, run.Translation);

        if (output.ExitCode == VerificationErrorsExitCode && Diagnostics.Any(diagnostic => diagnostic.IsError))
        {
            ErrorMapper Mapper = new(run.Translation, run.Compilations);
            return CreateVerifiedResult(compilationId, VerificationStatus.VerificationErrors, run.Translation) with { Diagnostics = Mapper.Map(Diagnostics) };
        }

        return CreateResult(compilationId, VerificationStatus.Failed, GetFailureMessage(output, Diagnostics));
    }

    /// <summary>
    /// Gets the message of a failure of Dafny.
    /// </summary>
    /// <param name="output">The outcome of the run.</param>
    /// <param name="diagnostics">The diagnostics read from the output.</param>
    /// <returns>The message.</returns>
    internal static string GetFailureMessage(DafnyRunOutput output, ImmutableArray<DafnyDiagnostic> diagnostics)
        => $"Dafny failed with exit code {output.ExitCode.ToString(CultureInfo.InvariantCulture)}: {GetFailureDetail(output, diagnostics)}";

    private static string GetFailureDetail(DafnyRunOutput output, ImmutableArray<DafnyDiagnostic> diagnostics)
    {
        if (diagnostics.FirstOrDefault(diagnostic => diagnostic.IsError) is DafnyDiagnostic FirstError)
        {
            DafnyLocation Location = FirstError.Location;

            return Location.FileName.Length > 0
                ? $"{Location.FileName}({Location.StartLine.ToString(CultureInfo.InvariantCulture)}): {FirstError.Message}"
                : FirstError.Message;
        }

        return output.ErrorLines.FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))?.Trim() ??
               output.OutputLines.FirstOrDefault(line => !string.IsNullOrWhiteSpace(line) && !DafnyOutputReader.IsJsonObject(line))?.Trim() ??
               "no error was reported.";
    }

    private VerificationResult VerifyTranslation(long compilationId, VerificationRun run)
    {
        string RunDirectory = Path.Combine(WorkingDirectory, Guid.NewGuid().ToString());

        try
        {
            if (!DafnyFileWriter.TryWrite(RunDirectory, run.Translation.DafnyFiles, run.Monitor, run.CancellationToken, out string Message))
                return CreateResult(compilationId, VerificationStatus.Failed, Message);

            // Stryker disable once Statement : the cancellation is already checked after each file, and no test can cancel between the last check and this one.
            run.CancellationToken.ThrowIfCancellationRequested();

            return DafnyRunner.TryRun(run.DafnyPath, DafnyRunner.GetArguments(run.LibraryPath, Options), RunDirectory, run.Monitor, run.CancellationToken, out DafnyRunOutput? Output, out Message)
                ? Interpret(compilationId, run, Output)
                : CreateResult(compilationId, VerificationStatus.Failed, Message);
        }
        finally
        {
            DeleteRunDirectory(RunDirectory);
        }
    }

    private static void DeleteRunDirectory(string runDirectory)
    {
        try
        {
            if (Directory.Exists(runDirectory))
                Directory.Delete(runDirectory, recursive: true);
        }
        catch (Exception)
        {
            // A run directory left behind is removed by a later cleanup of the working directory.
        }
    }
}
