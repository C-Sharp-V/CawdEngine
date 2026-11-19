namespace CSharpV.Cawd.Engine;

using System.Diagnostics;

/// <summary>
/// Represents a related location of a diagnostic of Dafny.
/// </summary>
/// <param name="Message">The message, with its arguments.</param>
/// <param name="Location">The location.</param>
[DebuggerDisplay("{Message,nq}")]
internal sealed record DafnyRelatedInformation(string Message, DafnyLocation Location);
