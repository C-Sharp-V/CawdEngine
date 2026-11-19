namespace CSharpV.Cawd.Engine;

using System.Collections.Immutable;

/// <summary>
/// Represents the outcome of a run of Dafny.
/// </summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="OutputLines">The lines written to the standard output.</param>
/// <param name="ErrorLines">The lines written to the standard error.</param>
internal sealed record DafnyRunOutput(int ExitCode, ImmutableArray<string> OutputLines, ImmutableArray<string> ErrorLines);
