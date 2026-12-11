namespace CSharpV.Cawd.Engine;

using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;

/// <content>
/// Creates the results of the verifications.
/// </content>
public sealed partial class Verifier
{
    private static VerificationResult CreateResult(long compilationId, VerificationStatus status, string message)
        => new()
        {
            CompilationId = compilationId,
            Status = status,
            Message = message,
        };

    private static VerificationResult CreateUnsupportedResult(long compilationId, TranslationResult translation)
        => new()
        {
            CompilationId = compilationId,
            Status = VerificationStatus.Unsupported,
            Diagnostics = TranslationConverter.ToDiagnostics(translation.UnsupportedFeatures),
            UnverifiedSymbols = TranslationConverter.ToUnverifiedSymbols(translation.UnverifiedSymbols),
        };

    private static VerificationResult CreateVerifiedResult(long compilationId, VerificationStatus status, TranslationResult translation)
        => new()
        {
            CompilationId = compilationId,
            Status = status,
            UnverifiedSymbols = TranslationConverter.ToUnverifiedSymbols(translation.UnverifiedSymbols),
            TrustedAssemblies = TranslationConverter.ToTrustedAssemblies(translation.TrustedAssemblies),
        };
}
