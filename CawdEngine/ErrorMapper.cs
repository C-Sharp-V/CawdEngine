namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Converts the errors of Dafny to diagnostics of the C# source.
/// </summary>
/// <param name="translation">The result of the translation that Dafny verified.</param>
/// <param name="compilations">The compilations of the code base.</param>
internal sealed partial class ErrorMapper(TranslationResult translation, ImmutableArray<Compilation> compilations)
{
    /// <summary>
    /// The identifier of a verification error.
    /// </summary>
    public const string VerificationErrorId = "CAWD9001";

    /// <summary>
    /// The identifier of an assertion batch whose verification exceeded the time limit or the resource limit.
    /// </summary>
    public const string LimitExceededId = "CAWD9002";

    /// <summary>
    /// The message that replaces the one of Dafny when the end of a loop cannot be proved.
    /// </summary>
    public const string LoopTerminationMessage = "cannot prove that the loop ends; try adding a call to Loop.Decreases at the start of its body, with a value that decreases at each iteration";

    /// <summary>
    /// Converts the errors of Dafny, ignoring the other diagnostics, removing the duplicates, and sorting them by location.
    /// </summary>
    /// <param name="diagnostics">The diagnostics of Dafny.</param>
    /// <returns>The converted errors.</returns>
    public ImmutableArray<VerificationDiagnostic> Map(ImmutableArray<DafnyDiagnostic> diagnostics)
    {
        List<VerificationDiagnostic> DiagnosticList = [];
        HashSet<VerificationDiagnostic> SeenSet = [];

        foreach (DafnyDiagnostic Diagnostic in diagnostics)
        {
            if (!Diagnostic.IsError)
                continue;

            VerificationDiagnostic Mapped = MapDiagnostic(Diagnostic);

            if (SeenSet.Add(Mapped))
                DiagnosticList.Add(Mapped);
        }

        return [
            .. DiagnosticList.OrderBy(diagnostic => diagnostic.Location.FilePath.Length == 0 ? 1 : 0)
                             .ThenBy(diagnostic => diagnostic.Location.FilePath, StringComparer.Ordinal)
                             .ThenBy(diagnostic => diagnostic.Location.Span.Start),
        ];
    }

    /// <summary>
    /// Converts one diagnostic of Dafny.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <returns>The converted diagnostic.</returns>
    public VerificationDiagnostic MapDiagnostic(DafnyDiagnostic diagnostic)
        => new()
        {
            Id = IsLimitExceeded(diagnostic.Message) ? LimitExceededId : VerificationErrorId,
            Severity = DiagnosticSeverity.Error,
            Message = diagnostic.Message == DafnyLoopTerminationMessage ? LoopTerminationMessage : MapIdentifiers(diagnostic.Message),
            Location = MapLocation(diagnostic.Location),
            RelatedLocations = [
                .. diagnostic.RelatedInformation.Select(related => new RelatedLocation
                {
                    Message = MapIdentifiers(related.Message),
                    Location = MapLocation(related.Location),
                }),
            ],
        };

    /// <summary>
    /// Checks whether a message of Dafny reports that the verification exceeded the time limit or the resource limit.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns><see langword="true"/> if a limit was exceeded; otherwise, <see langword="false"/>.</returns>
    public static bool IsLimitExceeded(string message)
        => (message.StartsWith("Verification of '", StringComparison.Ordinal) && message.Contains(" timed out after ", StringComparison.Ordinal)) ||
           message.StartsWith("Verification out of resource", StringComparison.Ordinal);

    /// <summary>
    /// Replaces the Dafny identifiers of a message with their C# names.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The message with C# names.</returns>
    public string MapIdentifiers(string message)
        => IdentifierRegex().Replace(message, match => IdentifierTable.TryGetValue(match.Value, out CSharpIdentifier? Identifier) ? Identifier.Source : match.Value);

    /// <summary>
    /// Converts a location of Dafny to a location of the C# source.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <returns>The location in the C# source, or the empty source span if it has no counterpart there.</returns>
    public SourceSpan MapLocation(DafnyLocation location)
    {
        if (!FileTable.TryGetValue(location.FileName, out DafnyFile? File) || File.TokenMap.IsEmpty)
            return SourceSpan.Empty;

        ImmutableArray<int> LineStarts = GetLineStarts(File);

        if (!TryGetOffset(LineStarts, File.Content.Length, location.StartLine, location.StartCharacter, out int Start) ||
            !TryGetOffset(LineStarts, File.Content.Length, location.EndLine, location.EndCharacter, out int End))
        {
            return SourceSpan.Empty;
        }

        TokenMapping StartToken = FindStartToken(File.TokenMap, Start);
        TextSpan Merged = MergeSpans(File.TokenMap, StartToken, Start, Math.Max(Start, End));

        return new SourceSpan
        {
            FilePath = StartToken.CSharpFilePath,
            Span = Merged,
            LineSpan = GetLineSpan(StartToken.CSharpFilePath, Merged),
        };
    }

    /// <summary>
    /// Gets the offsets of the start of each line of a text, where lines are separated by <c>\n</c>, <c>\r\n</c> or <c>\r</c>.
    /// </summary>
    /// <param name="content">The text.</param>
    /// <returns>The offsets.</returns>
    public static ImmutableArray<int> GetLineStarts(string content)
    {
        List<int> LineStartList = [0];

        for (int i = 0; i < content.Length; i++)
        {
            if (content[i] == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                i++;

            if (content[i] is '\r' or '\n')
                LineStartList.Add(i + 1);
        }

        return [.. LineStartList];
    }

    /// <summary>
    /// Converts a line and a character to an offset.
    /// </summary>
    /// <param name="lineStarts">The offsets of the start of each line.</param>
    /// <param name="length">The length of the text.</param>
    /// <param name="line">The line, starting at 1.</param>
    /// <param name="character">The character in the line, starting at 0.</param>
    /// <param name="offset">The offset, if the line exists, limited to the length of the text.</param>
    /// <returns><see langword="true"/> if the line exists; otherwise, <see langword="false"/>.</returns>
    public static bool TryGetOffset(ImmutableArray<int> lineStarts, int length, int line, int character, out int offset)
    {
        if (line < 1 || line > lineStarts.Length || character < 0)
        {
            offset = 0;
            return false;
        }

        offset = Math.Min(lineStarts[line - 1] + character, length);
        return true;
    }

    /// <summary>
    /// Finds the token at an offset: the token that contains it, or else the first token that starts after it, or else the last token.
    /// </summary>
    /// <param name="tokenMap">The tokens, sorted by their start, not empty.</param>
    /// <param name="offset">The offset.</param>
    /// <returns>The token.</returns>
    public static TokenMapping FindStartToken(ImmutableArray<TokenMapping> tokenMap, int offset)
    {
        foreach (TokenMapping Token in tokenMap)
        {
            if (Token.DafnySpan.Contains(offset) || Token.DafnySpan.Start > offset)
                return Token;
        }

        return tokenMap[^1];
    }

    /// <summary>
    /// Merges the C# span of a token with the spans of the tokens that intersect a range and that are in the same C# file.
    /// </summary>
    /// <param name="tokenMap">The tokens.</param>
    /// <param name="startToken">The token at the start of the range.</param>
    /// <param name="start">The start of the range.</param>
    /// <param name="end">The end of the range.</param>
    /// <returns>The merged span.</returns>
    public static TextSpan MergeSpans(ImmutableArray<TokenMapping> tokenMap, TokenMapping startToken, int start, int end)
    {
        int MergedStart = startToken.CSharpSpan.Start;
        int MergedEnd = startToken.CSharpSpan.End;

        foreach (TokenMapping Token in tokenMap)
        {
            if (Token.DafnySpan.Start < end &&
                start < Token.DafnySpan.End &&
                string.Equals(Token.CSharpFilePath, startToken.CSharpFilePath, StringComparison.Ordinal))
            {
                MergedStart = Math.Min(MergedStart, Token.CSharpSpan.Start);
                MergedEnd = Math.Max(MergedEnd, Token.CSharpSpan.End);
            }
        }

        return TextSpan.FromBounds(MergedStart, MergedEnd);
    }

    /// <summary>
    /// Gets the offsets of the start of each line of a Dafny file, computed only once per file.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>The offsets.</returns>
    internal ImmutableArray<int> GetLineStarts(DafnyFile file)
    {
        if (!LineStartTable.TryGetValue(file.Name, out ImmutableArray<int> LineStarts))
        {
            LineStarts = GetLineStarts(file.Content);
            LineStartTable.Add(file.Name, LineStarts);
        }

        return LineStarts;
    }

    private LinePositionSpan GetLineSpan(string filePath, TextSpan span)
        => TreeTable.TryGetValue(filePath, out SyntaxTree? Tree) && span.End <= Tree.Length
            ? Tree.GetLineSpan(span).Span
            : default;

    private static Dictionary<string, DafnyFile> CreateFileTable(ImmutableArray<DafnyFile> files)
    {
        Dictionary<string, DafnyFile> Table = new(StringComparer.Ordinal);

        foreach (DafnyFile Item in files)
            _ = Table.TryAdd(Item.Name, Item);

        return Table;
    }

    private static Dictionary<string, SyntaxTree> CreateTreeTable(ImmutableArray<Compilation> compilations)
    {
        Dictionary<string, SyntaxTree> Table = new(StringComparer.Ordinal);

        foreach (Compilation Compilation in compilations)
        {
            foreach (SyntaxTree Tree in Compilation.SyntaxTrees)
                _ = Table.TryAdd(Tree.FilePath, Tree);
        }

        return Table;
    }

    private const string DafnyLoopTerminationMessage = "cannot prove termination; try supplying a decreases clause for the loop";

    [GeneratedRegex("[A-Za-z0-9_]+", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    private readonly ImmutableDictionary<string, CSharpIdentifier> IdentifierTable = translation.IdentifiersHashTable;
    private readonly Dictionary<string, DafnyFile> FileTable = CreateFileTable(translation.DafnyFiles);
    private readonly Dictionary<string, SyntaxTree> TreeTable = CreateTreeTable(compilations);
    private readonly Dictionary<string, ImmutableArray<int>> LineStartTable = new(StringComparer.Ordinal);
}
