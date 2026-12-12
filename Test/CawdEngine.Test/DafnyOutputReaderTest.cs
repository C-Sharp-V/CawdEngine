namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.Text.Json.Nodes;
using NUnit.Framework;

[TestFixture]
internal class DafnyOutputReaderTest
{
    [Test]
    public void TestDiagnostic()
    {
        const string FileName = "c_0123456789abcdef.dfy";
        const string Message = "a postcondition could not be proved on this return path";
        const string RelatedMessage = "this is the postcondition that could not be proved";

        string Line = DafnyJson.Diagnostic(1, Message, DafnyJson.Location(FileName, 3, 4, 5, 6), related: [DafnyJson.Related(RelatedMessage, DafnyJson.Location(FileName, 2, 12, 2, 13))]);

        bool IsDiagnostic = DafnyOutputReader.TryReadDiagnostic(Line, out DafnyDiagnostic? Diagnostic);

        Assert.That(IsDiagnostic, Is.True);
        DafnyDiagnostic Result = Diagnostic ?? throw new AssertionException("The line is not a diagnostic.");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Severity, Is.EqualTo(1));
        Assert.That(Result.IsError, Is.True);
        Assert.That(Result.Source, Is.EqualTo("Verifier"));
        Assert.That(Result.Message, Is.EqualTo(Message));
        Assert.That(Result.Location, Is.EqualTo(new DafnyLocation(FileName, 3, 4, 5, 6)));
        Assert.That(Result.RelatedInformation, Is.EqualTo([new DafnyRelatedInformation(RelatedMessage, new DafnyLocation(FileName, 2, 12, 2, 13))]));
    }

    [Test]
    public void TestArguments()
    {
        string Line = DafnyJson.Diagnostic(1, "RHS (of type {1}) not assignable to LHS (of type {0}) {2} {x}", DafnyJson.Location("a.dfy", 1, 0, 1, 1), arguments: ["int", "bool"]);

        _ = DafnyOutputReader.TryReadDiagnostic(Line, out DafnyDiagnostic? Diagnostic);

        Assert.That(Diagnostic?.Message, Is.EqualTo("RHS (of type bool) not assignable to LHS (of type int) {2} {x}"));
    }

    [Test]
    public void TestNonStringArgument()
    {
        JsonObject Root = new()
        {
            ["type"] = "diagnostic",
            ["value"] = new JsonObject { ["severity"] = 1, ["defaultFormatMessage"] = "value {0}", ["arguments"] = new JsonArray(JsonValue.Create(42)) },
        };

        _ = DafnyOutputReader.TryReadDiagnostic(Root.ToJsonString(), out DafnyDiagnostic? Diagnostic);

        Assert.That(Diagnostic?.Message, Is.EqualTo("value 42"));
    }

    [Test]
    public void TestBooleanArgument()
    {
        JsonObject Root = new()
        {
            ["type"] = "diagnostic",
            ["value"] = new JsonObject { ["defaultFormatMessage"] = "value {0}", ["arguments"] = new JsonArray(JsonValue.Create(true)) },
        };

        _ = DafnyOutputReader.TryReadDiagnostic(Root.ToJsonString(), out DafnyDiagnostic? Diagnostic);

        Assert.That(Diagnostic?.Message, Is.EqualTo("value true"), "An argument that is not a string is written as in the JSON text.");
    }

    [Test]
    public void TestWrongKinds()
    {
        const string FileName = "a.dfy";
        const string Message = "value {0}";

        JsonObject Root = new()
        {
            ["type"] = "diagnostic",
            ["value"] = new JsonObject
            {
                ["severity"] = "1",
                ["source"] = 1,
                ["defaultFormatMessage"] = Message,
                ["arguments"] = 1,
                ["location"] = new JsonObject { ["filename"] = FileName, ["range"] = new JsonObject { ["start"] = 1, ["end"] = 1 } },
                ["relatedInformation"] = 1,
            },
        };

        _ = DafnyOutputReader.TryReadDiagnostic(Root.ToJsonString(), out DafnyDiagnostic? Diagnostic);

        Assert.That(Diagnostic, Is.EqualTo(new DafnyDiagnostic(0, string.Empty, Message, new DafnyLocation(FileName, 0, 0, 0, 0), [])), "A property of the wrong kind is ignored.");
    }

    [Test]
    public void TestNullFileName()
    {
        string Line = DafnyJson.Diagnostic(1, "file x.dfy not found", DafnyJson.Location(null, -1, -2, -1, -2));

        _ = DafnyOutputReader.TryReadDiagnostic(Line, out DafnyDiagnostic? Diagnostic);

        Assert.That(Diagnostic?.Location, Is.EqualTo(DafnyLocation.Empty));
    }

    [Test]
    public void TestMissingProperties()
    {
        JsonObject Root = new() { ["type"] = "diagnostic", ["value"] = new JsonObject { ["location"] = new JsonObject { ["filename"] = "a.dfy", ["range"] = new JsonObject() } } };
        JsonObject NoRange = new() { ["type"] = "diagnostic", ["value"] = new JsonObject { ["location"] = new JsonObject { ["filename"] = "a.dfy" }, ["relatedInformation"] = new JsonArray(JsonValue.Create(1)) } };

        _ = DafnyOutputReader.TryReadDiagnostic(Root.ToJsonString(), out DafnyDiagnostic? Diagnostic);
        _ = DafnyOutputReader.TryReadDiagnostic(NoRange.ToJsonString(), out DafnyDiagnostic? NoRangeDiagnostic);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Diagnostic, Is.EqualTo(new DafnyDiagnostic(0, string.Empty, string.Empty, new DafnyLocation("a.dfy", 0, 0, 0, 0), [])));
        Assert.That(NoRangeDiagnostic?.Location, Is.EqualTo(DafnyLocation.Empty));
        Assert.That(NoRangeDiagnostic?.RelatedInformation, Is.Empty);
    }

    [Test]
    public void TestOtherLines()
    {
        const string NotJson = "Prover error: Model parsing error";

        string Array = new JsonArray(JsonValue.Create(1)).ToJsonString();
        string NoValue = new JsonObject { ["type"] = "diagnostic" }.ToJsonString();
        string OtherType = new JsonObject { ["type"] = "other", ["value"] = new JsonObject() }.ToJsonString();
        const string Invalid = $"{{{NotJson}";

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyOutputReader.TryReadDiagnostic(DafnyJson.Status("Dafny program verifier finished"), out _), Is.False);
        Assert.That(DafnyOutputReader.TryReadDiagnostic(NotJson, out _), Is.False);
        Assert.That(DafnyOutputReader.TryReadDiagnostic(Array, out _), Is.False);
        Assert.That(DafnyOutputReader.TryReadDiagnostic(NoValue, out _), Is.False);
        Assert.That(DafnyOutputReader.TryReadDiagnostic(OtherType, out _), Is.False);
        Assert.That(DafnyOutputReader.TryReadDiagnostic(Invalid, out _), Is.False);
        Assert.That(DafnyOutputReader.IsJsonObject(DafnyJson.Status("x")), Is.True);
        Assert.That(DafnyOutputReader.IsJsonObject(NotJson), Is.False);
        Assert.That(DafnyOutputReader.IsJsonObject(Invalid), Is.False);
    }

    [Test]
    public void TestReadDiagnostics()
    {
        ImmutableArray<string> Lines = ["Prover error", DafnyJson.Diagnostic(2, "warning", TestLocation()), DafnyJson.Status("done"), DafnyJson.Diagnostic(1, "error", TestLocation())];

        ImmutableArray<DafnyDiagnostic> Diagnostics = DafnyOutputReader.ReadDiagnostics(Lines);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Diagnostics, Has.Length.EqualTo(2));
        Assert.That(Diagnostics[0].IsError, Is.False);
        Assert.That(Diagnostics[1].Message, Is.EqualTo("error"));
    }

    private static JsonObject TestLocation()
        => DafnyJson.Location("a.dfy", 1, 0, 1, 1);
}
