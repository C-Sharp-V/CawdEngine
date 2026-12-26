namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[TestFixture]
internal class SymbolResolverTest
{
    private const string LibrarySource = """
        namespace Lib
        {
            public partial class Shape { public class Inner { public class Deeper { } } }
            public partial class Shape { }
            namespace Sub { public enum Color { Red } }
        }
        public delegate void Handler();
        """;

    private const string ApplicationSource = """
        System.Console.WriteLine();
        namespace App { public class Square : Lib.Shape { public void M() { } } }
        """;

    [Test]
    public void TestAllTypes()
    {
        ImmutableArray<Compilation> Compilations = CreateCompilations();

        bool IsResolved = SymbolResolver.TryResolve([], Compilations, out ImmutableArray<ISymbol> Symbols, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsResolved, Is.True);
        Assert.That(Message, Is.Empty);
        Assert.That(Symbols.Select(p => p.ToDisplayString()).First(), Is.EqualTo("App.Square"), "The types are in the order of the compilations.");
        Assert.That(Symbols.Select(p => p.ToDisplayString()).Skip(1), Is.EquivalentTo(["Handler", "Lib.Shape", "Lib.Shape.Inner", "Lib.Shape.Inner.Deeper", "Lib.Sub.Color"]), "Partial types are listed once, and nested types are listed.");
    }

    [Test]
    public void TestIds()
    {
        ImmutableArray<Compilation> Compilations = CreateCompilations();

        bool IsResolved = SymbolResolver.TryResolve(["T:App.Square", "T:Lib.Shape"], Compilations, out ImmutableArray<ISymbol> Symbols, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsResolved, Is.True);
        Assert.That(Message, Is.Empty);
        Assert.That(Symbols.Select(p => p.ToDisplayString()), Is.EqualTo(["App.Square", "Lib.Shape"]));
        Assert.That(SymbolEqualityComparer.Default.Equals(Symbols[1].ContainingAssembly, Compilations[1].Assembly), Is.True, "Lib.Shape is resolved in the compilation that declares it.");
    }

    [Test]
    public void TestIdOfRetargetedType()
    {
        MetadataReference CoreLibrary = MetadataReference.CreateFromFile(Sample.CoreLibraryPath);
        MetadataReference Linq = MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location);
        CSharpCompilation Library = CSharpCompilation.Create(Sample.OtherAssemblyName, [CSharpSyntaxTree.ParseText(LibrarySource)], [CoreLibrary, Linq], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpCompilation Application = CSharpCompilation.Create(Sample.AssemblyName, [], [CoreLibrary, Library.ToMetadataReference()], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        INamedTypeSymbol? Retargeted = Application.GetTypeByMetadataName("Lib.Shape");

        bool IsResolved = SymbolResolver.TryResolve(["T:Lib.Shape"], [Application, Library], out ImmutableArray<ISymbol> Symbols, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Retargeted?.ContainingAssembly, Is.Not.SameAs(Library.Assembly), "The application sees a retargeted copy of the type.");
        Assert.That(Retargeted?.Locations.Any(location => location.IsInSource), Is.True);
        Assert.That(IsResolved, Is.True);
        Assert.That(Symbols[0].ContainingAssembly, Is.SameAs(Library.Assembly), "The type is resolved in the compilation that declares it.");
    }

    [Test]
    public void TestIdNotFound()
    {
        const string MethodId = "M:App.Square.M";
        const string MetadataTypeId = "T:System.Object";

        ImmutableArray<Compilation> Compilations = CreateCompilations();

        _ = SymbolResolver.TryResolve([MethodId], Compilations, out ImmutableArray<ISymbol> Symbols, out string Message);
        _ = SymbolResolver.TryResolve([MetadataTypeId], Compilations, out _, out string MetadataMessage);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Symbols, Is.Empty);
        Assert.That(Message, Is.EqualTo($"The symbol {MethodId} was not found."));
        Assert.That(MetadataMessage, Is.EqualTo($"The symbol {MetadataTypeId} was not found."));
    }

    [Test]
    public void TestImplicitlyDeclaredType()
    {
        // The types declared in a script are nested in the script class, which is implicitly declared.
        SyntaxTree Tree = CSharpSyntaxTree.ParseText("class Inner { }", new CSharpParseOptions(kind: SourceCodeKind.Script));
        CSharpCompilation Compilation = CSharpCompilation.CreateScriptCompilation(Sample.AssemblyName, Tree, [MetadataReference.CreateFromFile(Sample.CoreLibraryPath)]);
        INamedTypeSymbol ScriptClass = Compilation.ScriptClass ?? throw new AssertionException("No script class.");

        ImmutableArray<ISymbol> Symbols = SymbolResolver.GetAllSourceTypes([Compilation]);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ScriptClass.IsImplicitlyDeclared, Is.True);
        Assert.That(SymbolResolver.IsImplicitlyDeclared(ScriptClass), Is.True);
        Assert.That(Symbols.Select(p => p.Name), Is.EqualTo(["Inner"]), "The nested types of an implicitly declared type are listed.");
    }

    [Test]
    public void TestPartialProgramClass()
    {
        const string Source = """
            return;
            public partial class Program { }
            """;

        CSharpCompilation Compilation = CSharpCompilation.Create(Sample.AssemblyName, [CSharpSyntaxTree.ParseText(Source)], [MetadataReference.CreateFromFile(Sample.CoreLibraryPath)], new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        ImmutableArray<ISymbol> Symbols = SymbolResolver.GetAllSourceTypes([Compilation]);

        Assert.That(Symbols.Select(p => p.Name), Is.EqualTo(["Program"]), "The class of top-level statements is listed when it is also declared explicitly.");
    }

    [Test]
    public void TestExtensionBlocks()
    {
        const string Source = """
            public static class Extensions
            {
                extension(int value) { public int Same() => value; }
                extension<T>(T item) { public T Self() => item; }
                public class Inner { }
            }
            """;

        CSharpCompilation Compilation = CSharpCompilation.Create(Sample.AssemblyName, [CSharpSyntaxTree.ParseText(Source)], [MetadataReference.CreateFromFile(Sample.CoreLibraryPath)], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        INamedTypeSymbol? Extensions = Compilation.GetTypeByMetadataName("Extensions");

        ImmutableArray<ISymbol> Symbols = SymbolResolver.GetAllSourceTypes([Compilation]);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Compilation.GetDiagnostics(), Is.Empty);
        Assert.That(Extensions?.GetTypeMembers().Count(type => type.IsExtension), Is.EqualTo(2));
        Assert.That(Symbols.Select(p => p.Name), Is.EqualTo(["Extensions", "Inner"]), "The extension blocks are not listed.");
    }

    private static ImmutableArray<Compilation> CreateCompilations()
    {
        MetadataReference CoreLibrary = MetadataReference.CreateFromFile(Sample.CoreLibraryPath);
        MetadataReference Console = MetadataReference.CreateFromFile(typeof(Console).Assembly.Location);
        CSharpCompilation Library = CSharpCompilation.Create(Sample.OtherAssemblyName, [CSharpSyntaxTree.ParseText(LibrarySource)], [CoreLibrary], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpCompilation Application = CSharpCompilation.Create(Sample.AssemblyName, [CSharpSyntaxTree.ParseText(ApplicationSource)], [CoreLibrary, Console, Library.ToMetadataReference()], new CSharpCompilationOptions(OutputKind.ConsoleApplication));

        return [Application, Library];
    }
}
