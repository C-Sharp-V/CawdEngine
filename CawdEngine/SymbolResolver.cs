namespace CSharpV.Cawd.Engine;

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

/// <summary>
/// Obtains the symbols to translate.
/// </summary>
internal static class SymbolResolver
{
    /// <summary>
    /// Gets the symbols to translate: the types whose identifiers are given, or all the types declared in the source of the compilations.
    /// </summary>
    /// <param name="symbolIds">The documentation comment identifiers of the types, or an empty array for all types.</param>
    /// <param name="compilations">The compilations.</param>
    /// <param name="symbols">The symbols, if successful.</param>
    /// <param name="message">The reason of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if all the identifiers were resolved; otherwise, <see langword="false"/>.</returns>
    public static bool TryResolve(ImmutableArray<string> symbolIds, ImmutableArray<Compilation> compilations, out ImmutableArray<ISymbol> symbols, out string message)
    {
        if (symbolIds.IsEmpty)
        {
            symbols = GetAllSourceTypes(compilations);
            message = string.Empty;
            return true;
        }

        List<ISymbol> SymbolList = [];

        foreach (string SymbolId in symbolIds)
        {
            if (!TryResolveId(SymbolId, compilations, out INamedTypeSymbol? Type))
            {
                symbols = [];
                message = $"The symbol {SymbolId} was not found.";
                return false;
            }

            SymbolList.Add(Type);
        }

        symbols = [.. SymbolList];
        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets all the named types declared in the source of the compilations, including nested types, excluding implicitly declared types and extension blocks.
    /// </summary>
    /// <param name="compilations">The compilations.</param>
    /// <returns>The types, in the order of the compilations.</returns>
    public static ImmutableArray<ISymbol> GetAllSourceTypes(ImmutableArray<Compilation> compilations)
    {
        List<ISymbol> SymbolList = [];

        foreach (Compilation Compilation in compilations)
            AddNamespaceTypes(Compilation.Assembly.GlobalNamespace, SymbolList);

        return [.. SymbolList];
    }

    private static bool TryResolveId(string symbolId, ImmutableArray<Compilation> compilations, [NotNullWhen(true)] out INamedTypeSymbol? type)
    {
        foreach (Compilation Compilation in compilations)
        {
            if (DocumentationCommentId.GetFirstSymbolForDeclarationId(symbolId, Compilation) is INamedTypeSymbol Found &&
                IsDeclaredInSource(Found, Compilation))
            {
                type = Found;
                return true;
            }
        }

        type = null;
        return false;
    }

    // Stryker disable once Linq : the locations of a type are either all in source or all in metadata.
    private static bool IsDeclaredInSource(INamedTypeSymbol type, Compilation compilation)
        => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) &&
           type.Locations.Any(location => location.IsInSource);

    private static void AddNamespaceTypes(INamespaceSymbol namespaceSymbol, List<ISymbol> symbolList)
    {
        foreach (INamespaceOrTypeSymbol Member in namespaceSymbol.GetMembers())
        {
            if (Member is INamespaceSymbol Nested)
                AddNamespaceTypes(Nested, symbolList);
            else if (Member is INamedTypeSymbol Type)
                AddType(Type, symbolList);
        }
    }

    private static void AddType(INamedTypeSymbol type, List<ISymbol> symbolList)
    {
        // Roslyn sees an extension block as a nested type, but its members are translated with the static class that contains it.
        if (type.IsExtension)
            return;

        if (!IsImplicitlyDeclared(type))
            symbolList.Add(type);

        foreach (INamedTypeSymbol Nested in type.GetTypeMembers())
            AddType(Nested, symbolList);
    }

    /// <summary>
    /// Checks whether a type is implicitly declared. Roslyn doesn't mark the class of top-level statements as implicitly declared, but its only declaration is the compilation unit.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> if the type is implicitly declared; otherwise, <see langword="false"/>.</returns>
    internal static bool IsImplicitlyDeclared(INamedTypeSymbol type)
        => type.IsImplicitlyDeclared ||
           type.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is CompilationUnitSyntax);
}
