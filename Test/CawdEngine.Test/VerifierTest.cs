namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using CSharpV.Cawd.Interface;
using CSharpV.Cawd.Translation;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

// These tests run the Dafny found in PATH, which must be version 4.11.
[TestFixture]
internal class VerifierTest
{
    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestVerified()
    {
        int HeartbeatCount = 0;
        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), () => HeartbeatCount++, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.CompilationId, Is.EqualTo(Sample.CompilationId));
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Verified));
        Assert.That(Result.Message, Is.Empty);
        Assert.That(Result.Diagnostics, Is.Empty);
        Assert.That(Result.IsTruncated, Is.False);
        Assert.That(HeartbeatCount, Is.GreaterThan(0));
        Assert.That(Directory.GetDirectories(WorkingDirectory), Is.Empty, "The run directory is deleted.");
        Assert.That(Directory.GetFiles(WorkingDirectory, "CawdFramework-*.doo"), Has.Length.EqualTo(1));
    }

    [Test]
    public void TestVerificationError()
    {
        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.FailingSource), Sample.NoHeartbeat, CancellationToken.None);

        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.VerificationErrors), Result.Message);

        VerificationDiagnostic Diagnostic = Result.Diagnostics[0];
        string Postcondition = Sample.FailingSource.Substring(Diagnostic.Location.Span.Start, Diagnostic.Location.Span.Length);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Message, Is.Empty);
        Assert.That(Result.Diagnostics, Has.Length.EqualTo(1));
        Assert.That(Diagnostic.Id, Is.EqualTo("CAWD9001"));
        Assert.That(Diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(Diagnostic.Message, Is.EqualTo("a postcondition could not be proved on this return path"));
        Assert.That(Diagnostic.Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Diagnostic.Location.LineSpan.Start.Line, Is.EqualTo(6));
        Assert.That(Diagnostic.RelatedLocations, Has.Length.EqualTo(1));
        Assert.That(Diagnostic.RelatedLocations[0].Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Diagnostic.RelatedLocations[0].Location.LineSpan.Start.Line, Is.EqualTo(4));
        Assert.That(Postcondition, Is.Not.Empty);
    }

    [Test]
    public void TestLoopTerminationError()
    {
        const string Source = """
            namespace My;

            public static class Merger
            {
                /// <summary>Counts the items.</summary>
                public static int Count(int first, int second)
                {
                    int i = 0;
                    int j = 0;

                    while (i < first || j < second)
                    {
                        if (i < first)
                            i++;
                        else
                            j++;
                    }

                    return 0;
                }
            }
            """;

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Source), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.VerificationErrors), Result.Message);
        Assert.That(Result.Diagnostics.Select(diagnostic => diagnostic.Message), Is.EqualTo([ErrorMapper.LoopTerminationMessage]));
        Assert.That(Result.Diagnostics.Select(diagnostic => diagnostic.Location.LineSpan.Start.Line), Is.EqualTo([10]));
    }

    [Test]
    public void TestExtensionBlocks()
    {
        const string FailingPostcondition = "result &gt; value";
        const string Source = $$"""
            namespace My;

            public static class Extensions
            {
                extension(int value)
                {
                    /// <postcondition condition="result == value"/>
                    /// <nothrow/>
                    public int Same() { return value; }

                    /// <postcondition condition="{{FailingPostcondition}}"/>
                    /// <nothrow/>
                    public int Greater() { return value; }
                }

                extension<T>(T item)
                {
                    /// <nothrow/>
                    public T Self() { return item; }
                }
            }
            """;

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Source), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.VerificationErrors), Result.Message);
        Assert.That(Result.Diagnostics.Select(p => p.Id), Is.EqualTo(["CAWD9001"]), "The members of the extension blocks are verified.");
        Assert.That(Result.Diagnostics.SelectMany(p => p.RelatedLocations).Select(p => p.Location.LineSpan.Start.Line), Is.EqualTo([10]));
    }

    [Test]
    public void TestCompilationError()
    {
        const string Source = "namespace My; public class Account { public void M() { x = 1; } }";

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Source), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.InvalidCodeBase));
        Assert.That(Result.Message, Is.EqualTo("The C# code doesn't compile."));
        Assert.That(Result.Diagnostics, Has.Length.EqualTo(1));
        Assert.That(Result.Diagnostics[0].Id, Is.EqualTo("CS0103"));
        Assert.That(Result.Diagnostics[0].Message, Is.EqualTo("The name 'x' does not exist in the current context"));
        Assert.That(Result.Diagnostics[0].Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Result.Diagnostics[0].Location.Span.Start, Is.EqualTo(Source.IndexOf('x', StringComparison.Ordinal)));
    }

    [Test]
    public void TestInvalidCodeBase()
    {
        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, CodeBase.Empty, Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.InvalidCodeBase));
        Assert.That(Result.Message, Is.EqualTo("The code base contains no project."));
        Assert.That(Result.Diagnostics, Is.Empty);
    }

    [Test]
    public void TestFrameworkLibraryNotWritten()
    {
        string FilePath = Path.Combine(WorkingDirectory, "File");
        File.WriteAllText(FilePath, string.Empty);
        Verifier Verifier = new(new VerifierOptions { WorkingDirectory = FilePath });

        VerificationResult Result = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Does.StartWith("The framework library could not be written: "));
    }

    [Test]
    public void TestTranslationFailure()
    {
        // The translation library throws ArgumentException when it is given no compilation.
        bool IsTranslated = Verifier.TryTranslate([], [], new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsTranslated, Is.False);
        Assert.That(Message, Does.StartWith("The translation failed: "));
    }

    [Test]
    public void TestTranslation()
    {
        bool IsTranslated = Translate(new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out TranslationResult Translation, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsTranslated, Is.True, Message);
        Assert.That(Message, Is.Empty);
        Assert.That(Translation.DafnyFiles, Is.Not.Empty);
    }

    [Test]
    public void TestTranslationHeartbeatFailure()
    {
        InvalidOperationException Expected = new("Stop.");
        HeartbeatMonitor Monitor = new(() => throw Expected);

        Assert.That(() => Translate(Monitor, CancellationToken.None, out _, out _), Throws.Exception.SameAs(Expected));
    }

    [Test]
    public void TestTranslationCancelled()
    {
        using CancellationTokenSource Source = new();
        Source.Cancel();

        Assert.That(() => Translate(new HeartbeatMonitor(Sample.NoHeartbeat), Source.Token, out _, out _), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void TestDafnyFilesNotWritten()
    {
        Verifier Verifier = CreateVerifier();
        VerificationResult First = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

        // The verifier keeps the path of the framework library, and creates the run directory in a working directory that is now a file.
        Directory.Delete(WorkingDirectory, recursive: true);
        File.WriteAllText(WorkingDirectory, string.Empty);
        VerificationResult Second = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);
        File.Delete(WorkingDirectory);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First.Status, Is.EqualTo(VerificationStatus.Verified), First.Message);
        Assert.That(Second.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Second.Message, Does.StartWith("The Dafny files could not be written: "));
        Assert.That(Second.Message, Does.Not.EndWith(".."));
    }

    [Test]
    public void TestDafnyRemovedAfterLocated()
    {
        string DafnyPath = Path.Combine(WorkingDirectory, "dafny.cmd");
        File.WriteAllText(DafnyPath, "@dafny %*");
        Verifier Verifier = new(new VerifierOptions { DafnyPath = DafnyPath, WorkingDirectory = WorkingDirectory });

        VerificationResult First = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);
        File.Delete(DafnyPath);
        VerificationResult Second = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First.Status, Is.EqualTo(VerificationStatus.Verified), First.Message);
        Assert.That(Second.Status, Is.EqualTo(VerificationStatus.Failed), "The location of Dafny is kept, and Dafny is not found when it is run.");
        Assert.That(Second.Message, Does.StartWith("Dafny could not be started: "));
        Assert.That(Directory.GetDirectories(WorkingDirectory), Is.Empty, "The run directory is deleted.");
    }

    [Test]
    public void TestRunDirectoryNotDeleted()
    {
        FileStream? LockedFile = null;

        void Heartbeat()
        {
            if (LockedFile is null && Directory.GetFiles(WorkingDirectory, "files.rsp", SearchOption.AllDirectories) is [string ResponseFile])
                LockedFile = new FileStream(Path.Combine(Path.GetDirectoryName(ResponseFile) ?? string.Empty, "locked.txt"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Heartbeat, CancellationToken.None);
        string[] RunDirectoryList = Directory.GetDirectories(WorkingDirectory);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(LockedFile, Is.Not.Null, "The heartbeat is called while Dafny runs.");
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Verified), "A failure to delete the run directory is ignored.");
        Assert.That(RunDirectoryList, Has.Length.EqualTo(1), "The run directory is left behind.");

        LockedFile?.Dispose();
    }

    [Test]
    public void TestSymbolNotFound()
    {
        const string SymbolId = "T:My.Missing";

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource, SymbolId), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.InvalidCodeBase));
        Assert.That(Result.Message, Is.EqualTo($"The symbol {SymbolId} was not found."));
    }

    [Test]
    public void TestSymbolFound()
    {
        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource, "T:My.Account"), Sample.NoHeartbeat, CancellationToken.None);

        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Verified), Result.Message);
    }

    [Test]
    public void TestUnsupported()
    {
        const string Source = "namespace My; public class Account { public double Rate(double x) { return x % 2; } }";

        VerificationResult Result = CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Source), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Unsupported));
        Assert.That(Result.Message, Is.Empty);
        Assert.That(Result.Diagnostics, Is.Not.Empty);
        Assert.That(Result.Diagnostics.Select(p => p.Id), Has.All.Matches<string>(p => p is not null && p.StartsWith("CAWD", StringComparison.Ordinal) && p.Length == 8));
        Assert.That(Result.Diagnostics.Select(p => p.Message), Has.None.StartsWith("CAWD"));
        Assert.That(Result.TrustedAssemblies, Is.Empty);
    }

    [Test]
    public void TestDafnyNotFound()
    {
        Verifier Verifier = new(new VerifierOptions { DafnyPath = Path.Combine(WorkingDirectory, "missing.exe"), WorkingDirectory = WorkingDirectory });

        VerificationResult Result = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Is.EqualTo("Dafny was not found. Install Dafny 4.11, for example with 'dotnet tool install --global dafny --version 4.11.0'."));
    }

    [Test]
    public void TestDafnyNotStarted()
    {
        // Dafny exists, but is opened without sharing, so Windows can't open it to start it. Starting a file that is not
        // a valid executable instead would make Windows show the "Unsupported 16-bit application" dialog.
        string LockedDafny = Path.Combine(WorkingDirectory, "dafny.exe");

        VerificationResult Result = VerifyWithLockedDafny(LockedDafny);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Does.StartWith("Dafny could not be started: "));
    }

    [Test]
    public void TestNullArguments()
    {
        Verifier Verifier = CreateVerifier();
        CodeBase NullCodeBase = Sample.CreateNull<CodeBase>();
        Action NullHeartbeat = Sample.CreateNull<Action>();
        VerifierOptions NullOptions = Sample.CreateNull<VerifierOptions>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => Verifier.Verify(Sample.CompilationId, NullCodeBase, Sample.NoHeartbeat, CancellationToken.None), Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("codeBase"));
        Assert.That(() => Verifier.Verify(Sample.CompilationId, CodeBase.Empty, NullHeartbeat, CancellationToken.None), Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("heartbeat"));
        Assert.That(() => new Verifier(NullOptions), Throws.ArgumentNullException.With.Property(nameof(ArgumentNullException.ParamName)).EqualTo("options"));
    }

    [Test]
    public void TestCancelledBeforeStart()
    {
        using CancellationTokenSource Source = new();
        Source.Cancel();

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, Source.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void TestCancelledBeforeDafnyIsLocated()
    {
        using CancellationTokenSource Source = new();
        Source.Cancel();
        Verifier Verifier = new(new VerifierOptions { DafnyPath = Path.Combine(WorkingDirectory, "missing.exe"), WorkingDirectory = WorkingDirectory });

        Assert.That(() => Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, Source.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void TestCancelledBeforeSymbolsAreResolved()
    {
        const int ParseAndDiagnosticCount = 2;
        int HeartbeatCount = 0;
        using CancellationTokenSource Source = new();

        void Heartbeat()
        {
            if (++HeartbeatCount == ParseAndDiagnosticCount)
                Source.Cancel();
        }

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource, "T:My.Missing"), Heartbeat, Source.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void TestHeartbeatExceptionIsThrownUnchanged()
    {
        InvalidOperationException Expected = new("Stop.");

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), () => throw Expected, CancellationToken.None), Throws.Exception.SameAs(Expected));
    }

    [Test]
    public void TestHeartbeatCancelsTranslation()
    {
        int HeartbeatCount = 0;
        const int ParseAndDiagnosticCount = 2;

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId,
                                                  Sample.CreateCodeBase(Sample.VerifiedSource),
                                                  () => { if (++HeartbeatCount > ParseAndDiagnosticCount) throw new OperationCanceledException(); },
                                                  CancellationToken.None),
                    Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void TestHeartbeatCancelsDafny()
    {
        OperationCanceledException Expected = new();
        int CallsAfterCancel = 0;
        bool IsCancelled = false;

        void Heartbeat()
        {
            if (IsCancelled)
                CallsAfterCancel++;

            if (Directory.GetFiles(WorkingDirectory, "files.rsp", SearchOption.AllDirectories).Length > 0)
            {
                IsCancelled = true;
                throw Expected;
            }
        }

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Heartbeat, CancellationToken.None), Throws.Exception.SameAs(Expected));

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(CallsAfterCancel, Is.Zero);
        Assert.That(Directory.GetDirectories(WorkingDirectory), Is.Empty, "The run directory is deleted.");
    }

    [Test]
    public void TestTokenCancelsDafny()
    {
        using CancellationTokenSource Source = new();

        void Heartbeat()
        {
            if (Directory.GetFiles(WorkingDirectory, "files.rsp", SearchOption.AllDirectories).Length > 0)
                Source.Cancel();
        }

        Assert.That(() => CreateVerifier().Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Heartbeat, Source.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(Directory.GetDirectories(WorkingDirectory), Is.Empty, "The run directory is deleted.");
    }

    [Test]
    public void TestConcurrentVerifications()
    {
        Verifier Verifier = CreateVerifier();
        string[] SourceList = [Sample.VerifiedSource, Sample.FailingSource, Sample.VerifiedSource];

        VerificationResult[] ResultList = [.. SourceList.AsParallel().AsOrdered().Select(p => Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(p), Sample.NoHeartbeat, CancellationToken.None))];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ResultList.Select(p => p.Status), Is.EqualTo([VerificationStatus.Verified, VerificationStatus.VerificationErrors, VerificationStatus.Verified]));
        Assert.That(Directory.GetFiles(WorkingDirectory, "CawdFramework-*.doo"), Has.Length.EqualTo(1));
    }

    private static bool Translate(HeartbeatMonitor monitor, CancellationToken cancellationToken, out TranslationResult translation, out string message)
    {
        bool IsBuilt = CompilationBuilder.TryBuild(Sample.CreateCodeBase(Sample.VerifiedSource),
                                                   new MetadataReferenceCache(),
                                                   new HeartbeatMonitor(Sample.NoHeartbeat),
                                                   CancellationToken.None,
                                                   out ImmutableArray<Compilation> Compilations,
                                                   out string BuildMessage);

        Assert.That(IsBuilt, Is.True, BuildMessage);

        return Verifier.TryTranslate(Compilations, SymbolResolver.GetAllSourceTypes(Compilations), monitor, cancellationToken, out translation, out message);
    }

    private VerificationResult VerifyWithLockedDafny(string dafnyPath)
    {
        using FileStream LockedFile = new(dafnyPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        Verifier Verifier = new(new VerifierOptions { DafnyPath = dafnyPath, WorkingDirectory = WorkingDirectory });

        return Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);
    }

    private Verifier CreateVerifier()
        => new(new VerifierOptions { WorkingDirectory = WorkingDirectory });
}
