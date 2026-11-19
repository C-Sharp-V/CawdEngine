namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

[TestFixture]
internal class TranslationConverterTest
{
    [Test]
    public void TestId()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(TranslationConverter.GetId(UnsupportedCode.GotoCase), Is.EqualTo("CAWD4002"));
        Assert.That(TranslationConverter.GetId(UnsupportedCode.None), Is.EqualTo("CAWD0000"));
    }

    [Test]
    public void TestDiagnostics()
    {
        const string Detail = "goto case is not supported.";

        SyntaxTree Tree = CSharpSyntaxTree.ParseText("class A { }", path: Sample.SourceFilePath);
        Location InSource = Location.Create(Tree, new TextSpan(6, 1));
        ImmutableArray<Unsupported> Features =
        [
            new Unsupported { Code = UnsupportedCode.GotoCase, Message = $"CAWD4002: {Detail}", Location = InSource },
            new Unsupported { Code = UnsupportedCode.FloatingPoint, Message = Detail },
        ];

        ImmutableArray<VerificationDiagnostic> Diagnostics = TranslationConverter.ToDiagnostics(Features);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Diagnostics, Has.Length.EqualTo(2));
        Assert.That(Diagnostics[0].Id, Is.EqualTo("CAWD4002"));
        Assert.That(Diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(Diagnostics[0].Message, Is.EqualTo(Detail));
        Assert.That(Diagnostics[0].Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Diagnostics[0].Location.Span, Is.EqualTo(new TextSpan(6, 1)));
        Assert.That(Diagnostics[0].Location.LineSpan, Is.EqualTo(new LinePositionSpan(new LinePosition(0, 6), new LinePosition(0, 7))));
        Assert.That(Diagnostics[0].RelatedLocations, Is.Empty);
        Assert.That(Diagnostics[1].Id, Is.EqualTo("CAWD3002"));
        Assert.That(Diagnostics[1].Message, Is.EqualTo(Detail), "A message without the identifier is kept.");
        Assert.That(Diagnostics[1].Location, Is.EqualTo(SourceSpan.Empty));
    }

    [Test]
    public void TestUnverifiedSymbols()
    {
        const string Name = "My.Account.Rate";
        const string Description = "Excluded.";

        ImmutableArray<UnverifiedSymbolData> Symbols = TranslationConverter.ToUnverifiedSymbols([new UnverifiedSymbol { Name = Name, Description = Description }]);

        Assert.That(Symbols, Is.EqualTo([new UnverifiedSymbolData { Name = Name, Description = Description, Location = SourceSpan.Empty }]));
    }

    [Test]
    public void TestTrustedAssemblies()
    {
        const string Name = "System.Runtime";

        ImmutableArray<TrustedAssemblyData> Assemblies = TranslationConverter.ToTrustedAssemblies([new TrustedAssembly { Name = Name, Version = new(10, 0), ContractVersion = new(1, 0) }]);

        Assert.That(Assemblies, Is.EqualTo([new TrustedAssemblyData { Name = Name, Version = new(10, 0), ContractVersion = new(1, 0) }]));
    }
}
