namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;

/// <summary>
/// Converts the parts of a translation result to the records of a verification result.
/// </summary>
internal static class TranslationConverter
{
    /// <summary>
    /// Converts the unsupported features of a translation to diagnostics.
    /// </summary>
    /// <param name="features">The unsupported features.</param>
    /// <returns>The diagnostics, in the same order.</returns>
    public static ImmutableArray<VerificationDiagnostic> ToDiagnostics(ImmutableArray<Unsupported> features)
        => [.. features.Select(ToDiagnostic)];

    /// <summary>
    /// Converts an unsupported feature to a diagnostic.
    /// </summary>
    /// <param name="feature">The unsupported feature.</param>
    /// <returns>The diagnostic.</returns>
    public static VerificationDiagnostic ToDiagnostic(Unsupported feature)
    {
        string Id = GetId(feature.Code);
        string Prefix = $"{Id}: ";

        return new VerificationDiagnostic
        {
            Id = Id,
            Severity = DiagnosticSeverity.Error,
            Message = feature.Message.StartsWith(Prefix, StringComparison.Ordinal) ? feature.Message[Prefix.Length..] : feature.Message,
            Location = SourceSpanConverter.FromLocation(feature.Location),
        };
    }

    /// <summary>
    /// Gets the identifier of an unsupported code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns><c>CAWD</c> followed by the value of the code in four decimal digits.</returns>
    public static string GetId(UnsupportedCode code)
        => $"CAWD{((int)code).ToString("D4", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Converts the unverified symbols of a translation.
    /// </summary>
    /// <param name="symbols">The unverified symbols.</param>
    /// <returns>The converted symbols, in the same order.</returns>
    public static ImmutableArray<UnverifiedSymbolData> ToUnverifiedSymbols(ImmutableArray<UnverifiedSymbol> symbols)
        => [
            .. symbols.Select(symbol => new UnverifiedSymbolData
            {
                Name = symbol.Name,
                Description = symbol.Description,
                Location = SourceSpanConverter.FromLocation(symbol.Location),
            }),
        ];

    /// <summary>
    /// Converts the trusted assemblies of a translation.
    /// </summary>
    /// <param name="assemblies">The trusted assemblies.</param>
    /// <returns>The converted assemblies, in the same order.</returns>
    public static ImmutableArray<TrustedAssemblyData> ToTrustedAssemblies(ImmutableArray<TrustedAssembly> assemblies)
        => [
            .. assemblies.Select(assembly => new TrustedAssemblyData
            {
                Name = assembly.Name,
                Version = assembly.Version,
                ContractVersion = assembly.ContractVersion,
            }),
        ];
}
