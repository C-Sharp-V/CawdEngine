namespace CSharpV.Cawd.Engine;

using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;

/// <summary>
/// Converts Roslyn locations to source spans.
/// </summary>
internal static class SourceSpanConverter
{
    /// <summary>
    /// Converts a Roslyn location to a source span, or to the empty source span if it is not in a syntax tree.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <returns>The source span.</returns>
    public static SourceSpan FromLocation(Location location)
        => location.SourceTree is SyntaxTree Tree
            ? new SourceSpan
            {
                FilePath = Tree.FilePath,
                Span = location.SourceSpan,
                LineSpan = location.GetLineSpan().Span,
            }
            : SourceSpan.Empty;
}
