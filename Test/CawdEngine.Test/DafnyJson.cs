namespace CSharpV.Cawd.Engine.Test;

using System.Linq;
using System.Text.Json.Nodes;

// Builds lines in the format of the --json-output option of Dafny 4.11.
internal static class DafnyJson
{
    public static JsonObject Location(string? fileName, int startLine, int startCharacter, int endLine, int endCharacter)
        => new()
        {
            ["filename"] = fileName,
            ["range"] = new JsonObject
            {
                ["start"] = new JsonObject { ["pos"] = 0, ["line"] = startLine, ["character"] = startCharacter },
                ["end"] = new JsonObject { ["pos"] = 0, ["line"] = endLine, ["character"] = endCharacter },
            },
        };

    public static JsonObject Related(string message, JsonObject location)
        => new()
        {
            ["location"] = location,
            ["arguments"] = new JsonArray(),
            ["defaultFormatMessage"] = message,
        };

    public static string Diagnostic(int severity, string message, JsonObject location, string[]? arguments = null, JsonObject[]? related = null)
        => new JsonObject
        {
            ["type"] = "diagnostic",
            ["value"] = new JsonObject
            {
                ["location"] = location,
                ["severity"] = severity,
                ["arguments"] = new JsonArray([.. (arguments ?? []).Select(p => JsonValue.Create(p))]),
                ["defaultFormatMessage"] = message,
                ["source"] = "Verifier",
                ["relatedInformation"] = new JsonArray([.. related ?? []]),
            },
        }.ToJsonString();

    public static string Status(string message)
        => new JsonObject { ["type"] = "status", ["value"] = message }.ToJsonString();
}
