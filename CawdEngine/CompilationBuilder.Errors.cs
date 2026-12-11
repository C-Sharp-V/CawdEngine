namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;

/// <content>
/// Gets the C# errors of the compilations.
/// </content>
internal static partial class CompilationBuilder
{
    /// <summary>
    /// The message of the result when the C# code has errors.
    /// </summary>
    public const string CompilationErrorMessage = "The C# code doesn't compile.";

    /// <summary>
    /// Gets the errors of the compilations, excluding the warnings treated as errors.
    /// </summary>
    /// <param name="compilations">The compilations.</param>
    /// <param name="monitor">The heartbeat of the verification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The errors.</returns>
    /// <exception cref="OperationCanceledException">The verification is cancelled.</exception>
    public static ImmutableArray<VerificationDiagnostic> GetErrors(ImmutableArray<Compilation> compilations, HeartbeatMonitor monitor, CancellationToken cancellationToken)
    {
        List<VerificationDiagnostic> ErrorList = [];

        foreach (Compilation Compilation in compilations)
        {
            foreach (Diagnostic Diagnostic in Compilation.GetDiagnostics(cancellationToken))
            {
                if (IsError(Diagnostic))
                    ErrorList.Add(ToVerificationDiagnostic(Diagnostic));
            }

            monitor.Beat();
        }

        return [.. ErrorList];
    }

    /// <summary>
    /// Checks whether a diagnostic is an error that is not a warning treated as an error.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <returns><see langword="true"/> if the diagnostic is an error; otherwise, <see langword="false"/>.</returns>
    public static bool IsError(Diagnostic diagnostic)
        => diagnostic.Severity == DiagnosticSeverity.Error && !diagnostic.IsWarningAsError;

    private static VerificationDiagnostic ToVerificationDiagnostic(Diagnostic diagnostic)
        => new()
        {
            Id = diagnostic.Id,
            Severity = DiagnosticSeverity.Error,
            Message = diagnostic.GetMessage(CultureInfo.InvariantCulture),
            Location = SourceSpanConverter.FromLocation(diagnostic.Location),
        };
}
