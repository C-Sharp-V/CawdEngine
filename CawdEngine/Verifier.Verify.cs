namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.Threading;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;

/// <content>
/// Performs the steps of a verification.
/// </content>
public sealed partial class Verifier
{
    /// <summary>
    /// Verifies a code base.
    /// </summary>
    /// <param name="compilationId">The compilation ID copied to the result.</param>
    /// <param name="codeBase">The code base to verify.</param>
    /// <param name="heartbeat">A callback called regularly to signal that the verification is still running. It can throw <see cref="OperationCanceledException"/> to cancel the verification.</param>
    /// <param name="cancellationToken">The token that cancels the verification.</param>
    /// <returns>The result of the verification.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="codeBase"/> or <paramref name="heartbeat"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException">The verification is cancelled, through <paramref name="cancellationToken"/> or by <paramref name="heartbeat"/>.</exception>
    public VerificationResult Verify(long compilationId, CodeBase codeBase, Action heartbeat, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codeBase);
        ArgumentNullException.ThrowIfNull(heartbeat);

        HeartbeatMonitor Monitor = new(heartbeat);

        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetDafnyPath(cancellationToken, out string DafnyExecutablePath, out string Message))
            return CreateResult(compilationId, VerificationStatus.Failed, Message);

        // Stryker disable once Statement : no test can cancel after Dafny is located and before this check.
        cancellationToken.ThrowIfCancellationRequested();

        if (!CompilationBuilder.TryBuild(codeBase, ReferenceCache, Monitor, cancellationToken, out ImmutableArray<Compilation> Compilations, out Message))
            return CreateResult(compilationId, VerificationStatus.InvalidCodeBase, Message);

        ImmutableArray<VerificationDiagnostic> Errors = CompilationBuilder.GetErrors(Compilations, Monitor, cancellationToken);

        if (!Errors.IsEmpty)
            return CreateResult(compilationId, VerificationStatus.InvalidCodeBase, CompilationBuilder.CompilationErrorMessage) with { Diagnostics = Errors };

        cancellationToken.ThrowIfCancellationRequested();

        if (!SymbolResolver.TryResolve(codeBase.SymbolIds, Compilations, out ImmutableArray<ISymbol> Symbols, out Message))
            return CreateResult(compilationId, VerificationStatus.InvalidCodeBase, Message);

        // Stryker disable once Statement : no test can cancel while the symbols are resolved.
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetFrameworkLibraryPath(out string LibraryPath, out Message) ||
            !TryTranslate(Compilations, Symbols, Monitor, cancellationToken, out TranslationResult Translation, out Message))
        {
            return CreateResult(compilationId, VerificationStatus.Failed, Message);
        }

        if (Translation.Status == TranslationStatus.Unsupported)
            return CreateUnsupportedResult(compilationId, Translation);

        VerificationRun Run = new(DafnyExecutablePath, LibraryPath, Translation, Compilations, Monitor, cancellationToken);
        return VerifyTranslation(compilationId, Run);
    }

    /// <summary>
    /// Translates the symbols with a new translator.
    /// </summary>
    /// <param name="compilations">The compilations.</param>
    /// <param name="symbols">The symbols to translate.</param>
    /// <param name="monitor">The heartbeat of the verification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="translation">The result of the translation, if successful.</param>
    /// <param name="message">The message of the failure, if the translation library threw an exception.</param>
    /// <returns><see langword="true"/> if the translation library returned a result; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The verification is cancelled.</exception>
    /// <exception cref="Exception">The exception thrown by the heartbeat callback.</exception>
    internal static bool TryTranslate(ImmutableArray<Compilation> compilations,
                                      ImmutableArray<ISymbol> symbols,
                                      HeartbeatMonitor monitor,
                                      CancellationToken cancellationToken,
                                      out TranslationResult translation,
                                      out string message)
    {
        TranslatorOptions TranslatorOptions = new()
        {
            NativeIntegerSize = NativeIntegerSize.Bits64,
            Heartbeat = _ => OnTranslationHeartbeat(monitor, cancellationToken),
        };

        try
        {
            Translator Translator = TranslatorFactory.Create(TranslatorOptions);
            translation = Translator.Translate(compilations.AsSpan(), symbols.AsSpan());
        }
        catch (Exception args) when (args is not OperationCanceledException && !monitor.HasFailed)
        {
            translation = TranslationResult.Empty;
            message = $"The translation failed: {args.Message}";
            return false;
        }

        message = string.Empty;
        return true;
    }

    private static void OnTranslationHeartbeat(HeartbeatMonitor monitor, CancellationToken cancellationToken)
    {
        monitor.Beat();
        cancellationToken.ThrowIfCancellationRequested();
    }
}
