namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Threading;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[TestFixture]
internal class InterpretTest
{
    private const string DafnyFileName = "c_0123456789abcdef.dfy";
    private const string SymbolName = "My.Account.Rate";
    private const string Description = "Excluded.";
    private const string TrustedName = "System.Private.CoreLib";

    [Test]
    public void TestVerified()
    {
        VerificationResult Result = Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(0, [DafnyJson.Status("done")], []));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.CompilationId, Is.EqualTo(Sample.CompilationId));
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Verified));
        Assert.That(Result.Message, Is.Empty);
        Assert.That(Result.Diagnostics, Is.Empty);
        Assert.That(Result.UnverifiedSymbols, Has.Length.EqualTo(1));
        Assert.That(Result.UnverifiedSymbols[0].Name, Is.EqualTo(SymbolName));
        Assert.That(Result.UnverifiedSymbols[0].Description, Is.EqualTo(Description));
        Assert.That(Result.TrustedAssemblies, Has.Length.EqualTo(1));
        Assert.That(Result.TrustedAssemblies[0].Name, Is.EqualTo(TrustedName));
        Assert.That(Result.TrustedAssemblies[0].Version, Is.EqualTo(new Version(10, 0, 0, 0)));
        Assert.That(Result.TrustedAssemblies[0].ContractVersion, Is.EqualTo(new Version(1, 2)));
    }

    [Test]
    public void TestVerificationErrors()
    {
        string Error = DafnyJson.Diagnostic(1, "assertion might not hold", DafnyJson.Location(DafnyFileName, 1, 0, 1, 1));
        string Warning = DafnyJson.Diagnostic(2, "a warning", DafnyJson.Location(DafnyFileName, 1, 0, 1, 1));

        VerificationResult Result = Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(4, [Error, Warning], []));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.VerificationErrors), "A warning among the errors doesn't make the run a failure.");
        Assert.That(Result.Message, Is.Empty);
        Assert.That(Result.Diagnostics, Has.Length.EqualTo(1), "Warnings are not reported.");
        Assert.That(Result.UnverifiedSymbols, Has.Length.EqualTo(1));
        Assert.That(Result.TrustedAssemblies, Has.Length.EqualTo(1));
    }

    [Test]
    public void TestVerificationErrorsWithoutError()
    {
        string Warning = DafnyJson.Diagnostic(2, "a warning", DafnyJson.Location(DafnyFileName, 1, 0, 1, 1));

        VerificationResult Result = Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(4, [Warning], ["Something went wrong."]));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Is.EqualTo("Dafny failed with exit code 4: Something went wrong."));
        Assert.That(Result.UnverifiedSymbols, Is.Empty);
        Assert.That(Result.TrustedAssemblies, Is.Empty);
    }

    [Test]
    public void TestResolutionError()
    {
        string Error = DafnyJson.Diagnostic(1, "RHS (of type {1}) not assignable to LHS (of type {0})", DafnyJson.Location(DafnyFileName, 3, 4, 3, 5), arguments: ["int", "bool"]);

        VerificationResult Result = Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(2, [Error, DafnyJson.Status("1 resolution/type errors detected")], ["ignored"]));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Is.EqualTo($"Dafny failed with exit code 2: {DafnyFileName}(3): RHS (of type bool) not assignable to LHS (of type int)"));
        Assert.That(Result.Diagnostics, Is.Empty);
    }

    [Test]
    public void TestCommandLineError()
    {
        string Error = DafnyJson.Diagnostic(1, "file x.dfy not found", DafnyJson.Location(null, -1, -2, -1, -2));

        VerificationResult Result = Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(1, [Error], []));

        Assert.That(Result.Message, Is.EqualTo("Dafny failed with exit code 1: file x.dfy not found"));
    }

    [Test]
    public void TestUnknownExitCode()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(3, [], [string.Empty, "  Crash.  "])).Message, Is.EqualTo("Dafny failed with exit code 3: Crash."));
        Assert.That(Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(-1, [DafnyJson.Status("x"), " ", "Prover error."], [])).Message, Is.EqualTo("Dafny failed with exit code -1: Prover error."));
        Assert.That(Verifier.Interpret(Sample.CompilationId, CreateRun(), new DafnyRunOutput(5, [], [])).Message, Is.EqualTo("Dafny failed with exit code 5: no error was reported."));
    }

    private static VerificationRun CreateRun()
    {
        Compilation Compilation = CSharpCompilation.Create(Sample.AssemblyName, [CSharpSyntaxTree.ParseText("class A { }", path: Sample.SourceFilePath)]);
        TranslationResult Translation = new()
        {
            DafnyFiles = [new DafnyFile { Name = DafnyFileName, Content = "class c { }", TokenMap = [new TokenMapping { DafnySpan = new(0, 5), CSharpFilePath = Sample.SourceFilePath, CSharpSpan = new(0, 5) }] }],
            UnverifiedSymbols = [new UnverifiedSymbol { Name = SymbolName, Description = Description }],
            TrustedAssemblies = [new TrustedAssembly { Name = TrustedName, Version = new(10, 0, 0, 0), ContractVersion = new(1, 2) }],
        };

        return new VerificationRun("dafny", "library.doo", Translation, [Compilation], new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None);
    }
}
