namespace CSharpV.Cawd.Engine;

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Reads the diagnostics that Dafny writes to its standard output with the <c>--json-output</c> option.
/// </summary>
internal static partial class DafnyOutputReader
{
    /// <summary>
    /// Reads the diagnostics of the output, and ignores the other lines.
    /// </summary>
    /// <param name="lines">The lines of the output.</param>
    /// <returns>The diagnostics, in the order of the output.</returns>
    public static ImmutableArray<DafnyDiagnostic> ReadDiagnostics(IEnumerable<string> lines)
    {
        List<DafnyDiagnostic> DiagnosticList = [];

        foreach (string Line in lines)
        {
            if (TryReadDiagnostic(Line, out DafnyDiagnostic? Diagnostic))
                DiagnosticList.Add(Diagnostic);
        }

        return [.. DiagnosticList];
    }

    /// <summary>
    /// Checks whether a line of the output is a JSON object.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> if the line is a JSON object; otherwise, <see langword="false"/>.</returns>
    public static bool IsJsonObject(string line)
    {
        if (!TryParse(line, out JsonDocument? Document))
            return false;

        using JsonDocument Parsed = Document;
        return Parsed.RootElement.ValueKind == JsonValueKind.Object;
    }

    /// <summary>
    /// Reads a line of the output as a diagnostic.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="diagnostic">The diagnostic, if the line is one.</param>
    /// <returns><see langword="true"/> if the line is a diagnostic; otherwise, <see langword="false"/>.</returns>
    public static bool TryReadDiagnostic(string line, [NotNullWhen(true)] out DafnyDiagnostic? diagnostic)
    {
        diagnostic = null;

        if (!TryParse(line, out JsonDocument? Document))
            return false;

        using JsonDocument Parsed = Document;
        JsonElement Root = Parsed.RootElement;

        if (Root.ValueKind != JsonValueKind.Object ||
            GetString(Root, "type") != "diagnostic" ||
            !Root.TryGetProperty("value", out JsonElement Value) ||
            Value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        diagnostic = new DafnyDiagnostic(GetInt(Value, "severity"),
                                         GetString(Value, "source"),
                                         GetMessage(Value),
                                         GetLocation(Value),
                                         GetRelatedInformation(Value));
        return true;
    }

    /// <summary>
    /// Replaces the placeholders <c>{0}</c>, <c>{1}</c> and so on of a message with its arguments.
    /// </summary>
    /// <param name="format">The message, with placeholders.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The message, with its arguments.</returns>
    public static string FormatMessage(string format, IReadOnlyList<string> arguments)
        => PlaceholderRegex().Replace(format, match => int.TryParse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int Index) && Index < arguments.Count
                                                       ? arguments[Index]
                                                       : match.Value);

    private static bool TryParse(string line, [NotNullWhen(true)] out JsonDocument? document)
    {
        document = null;

        if (!line.TrimStart().StartsWith('{'))
            return false;

        try
        {
            document = JsonDocument.Parse(line);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string GetMessage(JsonElement element)
    {
        List<string> ArgumentList = [];

        if (element.TryGetProperty("arguments", out JsonElement Arguments) && Arguments.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement Argument in Arguments.EnumerateArray())
                ArgumentList.Add(Argument.ValueKind == JsonValueKind.String ? Argument.ToString() : Argument.GetRawText());
        }

        return FormatMessage(GetString(element, "defaultFormatMessage"), ArgumentList);
    }

    private static DafnyLocation GetLocation(JsonElement element)
    {
        if (!element.TryGetProperty("location", out JsonElement Location) ||
            Location.ValueKind != JsonValueKind.Object ||
            GetString(Location, "filename") is not { Length: > 0 } FileName ||
            !Location.TryGetProperty("range", out JsonElement Range) ||
            Range.ValueKind != JsonValueKind.Object)
        {
            return DafnyLocation.Empty;
        }

        GetPosition(Range, "start", out int StartLine, out int StartCharacter);
        GetPosition(Range, "end", out int EndLine, out int EndCharacter);

        return new DafnyLocation(FileName, StartLine, StartCharacter, EndLine, EndCharacter);
    }

    private static void GetPosition(JsonElement range, string name, out int line, out int character)
    {
        // Stryker disable once Block : removing the else block changes nothing, since Stryker sets the out parameters to their default value, 0.
        if (range.TryGetProperty(name, out JsonElement Position) && Position.ValueKind == JsonValueKind.Object)
        {
            line = GetInt(Position, "line");
            character = GetInt(Position, "character");
        }
        else
        {
            line = 0;
            character = 0;
        }
    }

    private static ImmutableArray<DafnyRelatedInformation> GetRelatedInformation(JsonElement element)
    {
        if (!element.TryGetProperty("relatedInformation", out JsonElement Related) || Related.ValueKind != JsonValueKind.Array)
            return [];

        List<DafnyRelatedInformation> RelatedList = [];

        foreach (JsonElement Item in Related.EnumerateArray())
        {
            if (Item.ValueKind == JsonValueKind.Object)
                RelatedList.Add(new DafnyRelatedInformation(GetMessage(Item), GetLocation(Item)));
        }

        return [.. RelatedList];
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement Value) && Value.ValueKind == JsonValueKind.String
            ? Value.ToString()
            : string.Empty;

    private static int GetInt(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement Value) && Value.ValueKind == JsonValueKind.Number && Value.TryGetInt32(out int Result)
            ? Result
            : 0;

    [GeneratedRegex(@"\{(\d+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();
}
