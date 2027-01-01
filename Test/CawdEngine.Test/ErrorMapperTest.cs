namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

[TestFixture]
internal class ErrorMapperTest
{
    private const string DafnyFileName = "c_0123456789abcdef.dfy";
    private const string ExternalFileName = "c_fedcba9876543210.dfy";
    private const string Hash = "m_0011223344556677";
    private const string CSharpName = "Deposit";
    private const string CSharpSource = "class A\n{\n    int Deposit(int amount) { return amount; }\n}\n";

    // Line 1 is "method m_0011223344556677()", line 2 is "  ensures x", line 3 is "{ }".
    private const string DafnyContent = "method m_0011223344556677()\r\n  ensures x\r{ }\n";

    [Test]
    public void TestLineStarts()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ErrorMapper.GetLineStarts(string.Empty), Is.EqualTo([0]));
        Assert.That(ErrorMapper.GetLineStarts("a\nb\r\nc\rd"), Is.EqualTo([0, 2, 5, 7]));
        Assert.That(ErrorMapper.GetLineStarts("a\r"), Is.EqualTo([0, 2]));
    }

    [Test]
    public void TestLineStartsAreCached()
    {
        ErrorMapper Mapper = CreateMapper();
        DafnyFile File = new() { Name = DafnyFileName, Content = DafnyContent };

        int[]? First = ImmutableCollectionsMarshal.AsArray(Mapper.GetLineStarts(File));
        int[]? Second = ImmutableCollectionsMarshal.AsArray(Mapper.GetLineStarts(File));

        Assert.That(Second, Is.SameAs(First));
    }

    [Test]
    public void TestOffset()
    {
        ImmutableArray<int> LineStarts = [0, 10, 20];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ErrorMapper.TryGetOffset(LineStarts, 30, 2, 3, out int Offset), Is.True);
        Assert.That(Offset, Is.EqualTo(13));
        Assert.That(ErrorMapper.TryGetOffset(LineStarts, 25, 3, 9, out Offset), Is.True);
        Assert.That(Offset, Is.EqualTo(25), "The offset is limited to the length of the text.");
        Assert.That(ErrorMapper.TryGetOffset(LineStarts, 30, 0, 0, out _), Is.False);
        Assert.That(ErrorMapper.TryGetOffset(LineStarts, 30, 4, 0, out _), Is.False);
        Assert.That(ErrorMapper.TryGetOffset(LineStarts, 30, 1, -1, out _), Is.False);
    }

    [Test]
    public void TestStartToken()
    {
        TokenMapping First = CreateToken(0, 5, 100);
        TokenMapping Second = CreateToken(10, 15, 200);
        ImmutableArray<TokenMapping> TokenMap = [First, Second];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ErrorMapper.FindStartToken(TokenMap, 3), Is.SameAs(First));
        Assert.That(ErrorMapper.FindStartToken(TokenMap, 7), Is.SameAs(Second), "On white space, the next token is used.");
        Assert.That(ErrorMapper.FindStartToken(TokenMap, 20), Is.SameAs(Second), "After the last token, the last token is used.");
    }

    [Test]
    public void TestStartTokenSkipsEmptyToken()
    {
        TokenMapping Empty = CreateToken(5, 5, 100);
        TokenMapping Next = CreateToken(7, 10, 200);

        Assert.That(ErrorMapper.FindStartToken([Empty, Next], 5), Is.SameAs(Next), "An empty token does not contain the offset at its start.");
    }

    [Test]
    public void TestMergeSpans()
    {
        TokenMapping First = CreateToken(0, 5, 100);
        TokenMapping Second = CreateToken(6, 8, 50);
        TokenMapping Third = CreateToken(9, 12, 300);
        TokenMapping OtherFile = new() { DafnySpan = TextSpan.FromBounds(7, 9), CSharpFilePath = Sample.OtherSourceFilePath, CSharpSpan = new TextSpan(0, 1) };
        ImmutableArray<TokenMapping> TokenMap = [First, Second, OtherFile, Third];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ErrorMapper.MergeSpans(TokenMap, First, 0, 8), Is.EqualTo(TextSpan.FromBounds(50, 105)));
        Assert.That(ErrorMapper.MergeSpans(TokenMap, First, 0, 0), Is.EqualTo(new TextSpan(100, 5)), "An empty range keeps the start token only.");
        Assert.That(ErrorMapper.MergeSpans(TokenMap, Third, 9, 12), Is.EqualTo(new TextSpan(300, 5)));
    }

    [Test]
    public void TestMergeSpansSkipsAdjacentTokens()
    {
        TokenMapping Before = CreateToken(0, 5, 100);
        TokenMapping Middle = CreateToken(5, 8, 200);
        TokenMapping After = CreateToken(8, 12, 300);

        Assert.That(ErrorMapper.MergeSpans([Before, Middle, After], Middle, 5, 8), Is.EqualTo(new TextSpan(200, 5)), "Tokens that only touch the range are not merged.");
    }

    [Test]
    public void TestLimitExceeded()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ErrorMapper.IsLimitExceeded("Verification of 'L' timed out after 1 seconds. (the limit can be increased using --verification-time-limit)"), Is.True);
        Assert.That(ErrorMapper.IsLimitExceeded("Verification out of resource (L)"), Is.True);
        Assert.That(ErrorMapper.IsLimitExceeded("assertion might not hold"), Is.False);
        Assert.That(ErrorMapper.IsLimitExceeded("Verification of 'L' failed"), Is.False);
        Assert.That(ErrorMapper.IsLimitExceeded("The solver timed out after 1 seconds"), Is.False);
    }

    [TestCase("cannot prove termination; try supplying a decreases clause for the loop", "cannot prove that the loop ends; try adding a call to Loop.Decreases at the start of its body, with a value that decreases at each iteration")]
    [TestCase("cannot prove termination; try supplying a decreases clause", "cannot prove termination; try supplying a decreases clause")]
    public void TestLoopTerminationMessage(string message, string expectedMessage)
    {
        VerificationDiagnostic Mapped = CreateMapper().MapDiagnostic(new DafnyDiagnostic(1, "Verifier", message, DafnyLocation.Empty, []));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Mapped.Id, Is.EqualTo(ErrorMapper.VerificationErrorId));
        Assert.That(Mapped.Message, Is.EqualTo(expectedMessage));
    }

    [Test]
    public void TestIdentifiers()
    {
        ErrorMapper Mapper = CreateMapper();

        Assert.That(Mapper.MapIdentifiers($"call of {Hash}, {Hash}x and m_1"), Is.EqualTo($"call of {CSharpName}, {Hash}x and m_1"));
    }

    [Test]
    public void TestLocation()
    {
        ErrorMapper Mapper = CreateMapper();
        int Start = CSharpSource.IndexOf("int amount", StringComparison.Ordinal);

        // From "ensures" to "x": the spans of both tokens are merged.
        SourceSpan Location = Mapper.MapLocation(new DafnyLocation(DafnyFileName, 2, 2, 2, 11));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Location.Span, Is.EqualTo(new TextSpan(Start, 10)));
        Assert.That(Location.LineSpan, Is.EqualTo(new LinePositionSpan(new LinePosition(2, 16), new LinePosition(2, 26))));
    }

    [Test]
    public void TestLocationWithoutCounterpart()
    {
        ErrorMapper Mapper = CreateMapper();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Mapper.MapLocation(DafnyLocation.Empty), Is.EqualTo(SourceSpan.Empty));
        Assert.That(Mapper.MapLocation(new DafnyLocation("framework.dfy", 1, 0, 1, 1)), Is.EqualTo(SourceSpan.Empty));
        Assert.That(Mapper.MapLocation(new DafnyLocation(ExternalFileName, 1, 0, 1, 1)), Is.EqualTo(SourceSpan.Empty), "The file of an external type has no token map.");
        Assert.That(Mapper.MapLocation(new DafnyLocation(DafnyFileName, 9, 0, 9, 1)), Is.EqualTo(SourceSpan.Empty));
        Assert.That(Mapper.MapLocation(new DafnyLocation(DafnyFileName, 1, 0, 9, 1)), Is.EqualTo(SourceSpan.Empty));
    }

    [Test]
    public void TestLocationOutsideTree()
    {
        TranslationResult Translation = CreateTranslation([new TokenMapping { DafnySpan = new TextSpan(0, 6), CSharpFilePath = Sample.OtherSourceFilePath, CSharpSpan = new TextSpan(1, 2) },
                                                           new TokenMapping { DafnySpan = new TextSpan(7, 6), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(1000, 2) }]);
        ErrorMapper Mapper = new(Translation, [CreateCompilation()]);

        SourceSpan Unknown = Mapper.MapLocation(new DafnyLocation(DafnyFileName, 1, 0, 1, 1));
        SourceSpan TooFar = Mapper.MapLocation(new DafnyLocation(DafnyFileName, 1, 8, 1, 9));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Unknown.FilePath, Is.EqualTo(Sample.OtherSourceFilePath));
        Assert.That(Unknown.LineSpan, Is.Default);
        Assert.That(TooFar.LineSpan, Is.Default);
    }

    [Test]
    public void TestLocationAtEndOfTree()
    {
        int Start = CSharpSource.LastIndexOf('}');
        TranslationResult Translation = CreateTranslation([new TokenMapping { DafnySpan = new TextSpan(0, 6), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = TextSpan.FromBounds(Start, CSharpSource.Length) }]);
        ErrorMapper Mapper = new(Translation, [CreateCompilation()]);

        SourceSpan Location = Mapper.MapLocation(new DafnyLocation(DafnyFileName, 1, 0, 1, 1));

        Assert.That(Location.LineSpan, Is.EqualTo(new LinePositionSpan(new LinePosition(3, 0), new LinePosition(4, 0))), "A span that ends at the end of the source has a line span.");
    }

    [Test]
    public void TestMap()
    {
        ErrorMapper Mapper = CreateMapper();
        DafnyLocation InFile = new(DafnyFileName, 2, 10, 2, 11);
        DafnyLocation AtStart = new(DafnyFileName, 1, 0, 1, 6);
        DafnyRelatedInformation Related = new("this is the postcondition", AtStart);
        ImmutableArray<DafnyDiagnostic> Diagnostics =
        [
            new(1, "Verifier", "error without location", DafnyLocation.Empty, []),
            new(1, "Verifier", $"assertion of {Hash} might not hold", InFile, [Related]),
            new(2, "Verifier", "a warning", InFile, []),
            new(1, "Verifier", $"assertion of {Hash} might not hold", InFile, [Related]),
            new(1, "Verifier", "Verification out of resource (m)", AtStart, []),
        ];

        ImmutableArray<VerificationDiagnostic> Result = Mapper.Map(Diagnostics);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result, Has.Length.EqualTo(3), "Warnings are ignored, and duplicates are removed.");
        Assert.That(Result[0].Id, Is.EqualTo("CAWD9002"));
        Assert.That(Result[1].Id, Is.EqualTo("CAWD9001"));
        Assert.That(Result[1].Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(Result[1].Message, Is.EqualTo($"assertion of {CSharpName} might not hold"));
        Assert.That(Result[1].RelatedLocations, Has.Length.EqualTo(1));
        Assert.That(Result[1].RelatedLocations[0].Message, Is.EqualTo("this is the postcondition"));
        Assert.That(Result[1].RelatedLocations[0].Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Result[2].Message, Is.EqualTo("error without location"), "Diagnostics without a location come last.");
        Assert.That(Result[2].Location, Is.EqualTo(SourceSpan.Empty));
    }

    [Test]
    public void TestMapSortsByFile()
    {
        TranslationResult Translation = CreateTranslation([new TokenMapping { DafnySpan = new TextSpan(0, 6), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(1, 2) },
                                                           new TokenMapping { DafnySpan = new TextSpan(7, 6), CSharpFilePath = Sample.OtherSourceFilePath, CSharpSpan = new TextSpan(1, 2) }]);
        ErrorMapper Mapper = new(Translation, [CreateCompilation()]);
        ImmutableArray<DafnyDiagnostic> Diagnostics =
        [
            new(1, "Verifier", "first", new DafnyLocation(DafnyFileName, 1, 0, 1, 1), []),
            new(1, "Verifier", "second", new DafnyLocation(DafnyFileName, 1, 8, 1, 9), []),
        ];

        ImmutableArray<VerificationDiagnostic> Result = Mapper.Map(Diagnostics);

        Assert.That(Result[0].Message, Is.EqualTo("second"), $"{Sample.OtherSourceFilePath} comes before {Sample.SourceFilePath}.");
    }

    private static ErrorMapper CreateMapper()
    {
        int AmountStart = CSharpSource.IndexOf("int amount", StringComparison.Ordinal);
        int DepositStart = CSharpSource.IndexOf(CSharpName, StringComparison.Ordinal);
        int EnsuresStart = DafnyContent.IndexOf("ensures", StringComparison.Ordinal);

        TranslationResult Translation = CreateTranslation([new TokenMapping { DafnySpan = new TextSpan(0, 6), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(DepositStart, CSharpName.Length) },
                                                           new TokenMapping { DafnySpan = new TextSpan(EnsuresStart, 7), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(AmountStart, 3) },
                                                           new TokenMapping { DafnySpan = new TextSpan(EnsuresStart + 8, 1), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(AmountStart + 4, 6) }]);

        return new ErrorMapper(Translation, [CreateCompilation()]);
    }

    private static TranslationResult CreateTranslation(ImmutableArray<TokenMapping> tokenMap)
        => new()
        {
            DafnyFiles =
            [
                new DafnyFile { Name = DafnyFileName, Content = DafnyContent, TokenMap = tokenMap },
                new DafnyFile { Name = DafnyFileName, Content = string.Empty },
                new DafnyFile { Name = ExternalFileName, Content = DafnyContent },
            ],
            IdentifiersHashTable = ImmutableDictionary<string, CSharpIdentifier>.Empty.Add(Hash, new CSharpIdentifier { Source = CSharpName, FullIdentifier = "M:A.Deposit(System.Int32)" }),
        };

    private static TokenMapping CreateToken(int dafnyStart, int dafnyEnd, int csharpStart)
        => new() { DafnySpan = TextSpan.FromBounds(dafnyStart, dafnyEnd), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new TextSpan(csharpStart, 5) };

    private static CSharpCompilation CreateCompilation()
    {
        SyntaxTree Tree = CSharpSyntaxTree.ParseText(CSharpSource, path: Sample.SourceFilePath);
        SyntaxTree Duplicate = CSharpSyntaxTree.ParseText(string.Empty, path: Sample.SourceFilePath);

        return CSharpCompilation.Create(Sample.AssemblyName, [Tree, Duplicate]);
    }
}
