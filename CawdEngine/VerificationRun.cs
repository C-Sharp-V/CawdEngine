namespace CSharpV.Cawd.Engine;

using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;

/// <summary>
/// Represents the values needed to verify a successful translation with Dafny.
/// </summary>
/// <param name="DafnyPath">The path of Dafny.</param>
/// <param name="LibraryPath">The full path of the framework library.</param>
/// <param name="Translation">The result of the translation.</param>
/// <param name="Compilations">The compilations of the code base.</param>
/// <param name="Monitor">The heartbeat of the verification.</param>
/// <param name="CancellationToken">The cancellation token.</param>
[DebuggerDisplay("{DafnyPath,nq}")]
internal sealed record VerificationRun(string DafnyPath,
                                       string LibraryPath,
                                       TranslationResult Translation,
                                       ImmutableArray<Compilation> Compilations,
                                       HeartbeatMonitor Monitor,
                                       CancellationToken CancellationToken);
