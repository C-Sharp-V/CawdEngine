namespace CSharpV.Cawd.Engine;

using System.Collections.Immutable;
using System.Diagnostics;

/// <summary>
/// Represents a diagnostic that Dafny writes with the <c>--json-output</c> option.
/// </summary>
/// <param name="Severity">The severity: 1 for an error, 2 for a warning, 3 for an information, and 4 for a hint.</param>
/// <param name="Source">The part of Dafny that reports the diagnostic.</param>
/// <param name="Message">The message, with its arguments.</param>
/// <param name="Location">The location.</param>
/// <param name="RelatedInformation">The related locations.</param>
[DebuggerDisplay("{Source,nq}: {Message,nq}")]
internal sealed record DafnyDiagnostic(int Severity, string Source, string Message, DafnyLocation Location, ImmutableArray<DafnyRelatedInformation> RelatedInformation)
{
    /// <summary>
    /// The severity of an error.
    /// </summary>
    public const int ErrorSeverity = 1;

    /// <summary>
    /// Gets a value indicating whether the diagnostic is an error.
    /// </summary>
    public bool IsError => Severity == ErrorSeverity;
}
