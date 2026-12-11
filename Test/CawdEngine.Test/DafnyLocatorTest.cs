namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using CSharpV.Cawd.Interface;
using NUnit.Framework;

[TestFixture]
internal class DafnyLocatorTest
{
    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestExecutableName()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyLocator.GetExecutableName(isWindows: true), Is.EqualTo("dafny.exe"));
        Assert.That(DafnyLocator.GetExecutableName(isWindows: false), Is.EqualTo("dafny"));
    }

    [Test]
    public void TestFindGivenPath()
    {
        string Existing = CreateFile("dafny.exe");
        string Missing = Path.Combine(WorkingDirectory, "missing.exe");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyLocator.TryFind(Existing, pathVariable: null, "dafny.exe", out string FoundPath), Is.True);
        Assert.That(FoundPath, Is.EqualTo(Existing));
        Assert.That(DafnyLocator.TryFind(Missing, pathVariable: null, "dafny.exe", out _), Is.False);
    }

    [Test]
    public void TestFindInPath()
    {
        string First = Path.Combine(WorkingDirectory, "First");
        string Second = Path.Combine(WorkingDirectory, "Second");
        _ = Directory.CreateDirectory(First);
        _ = Directory.CreateDirectory(Second);
        string Expected = CreateFile(Path.Combine("Second", "dafny"));
        string PathVariable = $"{First}{Path.PathSeparator}{Path.PathSeparator}\"{Second}\"";

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyLocator.TryFind(string.Empty, PathVariable, "dafny", out string Found), Is.True);
        Assert.That(Found, Is.EqualTo(Expected));
        Assert.That(DafnyLocator.TryFind(string.Empty, $" {Second}", "dafny", out Found), Is.True, "The spaces around a folder are ignored.");
        Assert.That(Found, Is.EqualTo(Expected));
        Assert.That(DafnyLocator.TryFind(string.Empty, First, "dafny", out string NotFound), Is.False);
        Assert.That(NotFound, Is.Empty);
        Assert.That(DafnyLocator.TryFind(string.Empty, pathVariable: null, "dafny", out _), Is.False);
    }

    [Test]
    public void TestParseVersion()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyLocator.TryParseVersion("4.11.0+fcb2042d6d043a2634f0854338c08feeaaaf4ae2", out Version Version), Is.True);
        Assert.That(Version, Is.EqualTo(new Version(4, 11, 0)));
        Assert.That(DafnyLocator.TryParseVersion(" 4.10.1 ", out Version), Is.True);
        Assert.That(Version, Is.EqualTo(new Version(4, 10, 1)));
        Assert.That(DafnyLocator.TryParseVersion("Dafny 4.11.0", out _), Is.False);
        Assert.That(DafnyLocator.TryParseVersion("+4.11.0", out _), Is.False);
        Assert.That(DafnyLocator.TryParseVersion(string.Empty, out _), Is.False);
    }

    [Test]
    public void TestCompatible()
    {
        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(DafnyLocator.IsCompatible(new Version(4, 11, 0)), Is.True);
        Assert.That(DafnyLocator.IsCompatible(new Version(4, 11, 7)), Is.True);
        Assert.That(DafnyLocator.IsCompatible(new Version(4, 10, 0)), Is.False);
        Assert.That(DafnyLocator.IsCompatible(new Version(5, 11, 0)), Is.False);
    }

    [Test]
    public void TestSupportedVersion()
    {
        string Fake = CreateFile("dafny.cmd", "@echo 4.11.0+abc");

        bool IsCompatible = DafnyLocator.TryCheckVersion(Fake, DafnyLocator.VersionTimeout, CancellationToken.None, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCompatible, Is.True, Message);
        Assert.That(Message, Is.Empty);
    }

    [Test]
    public void TestVersionNotStarted()
    {
        bool IsCompatible = DafnyLocator.TryCheckVersion(Path.Combine(WorkingDirectory, "missing.exe"), DafnyLocator.VersionTimeout, CancellationToken.None, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCompatible, Is.False);
        Assert.That(Message, Does.StartWith("Dafny could not be started: "));
    }

    [Test]
    public void TestUnsupportedVersion()
    {
        string Fake = CreateFile("dafny.cmd", "@echo 4.10.0+abc");

        VerificationResult Result = Verify(Fake);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Result.Message, Is.EqualTo("Dafny version 4.10.0 is not supported: install Dafny 4.11."));
    }

    [Test]
    public void TestUnknownVersion()
    {
        string Garbage = CreateFile("garbage.cmd", "@echo Dafny");
        string Silent = CreateFile("silent.cmd", "@exit /b 0");
        string ErrorOnly = CreateFile("error.cmd", "@echo 4.11.0 1>&2");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Verify(Garbage).Message, Is.EqualTo("The version of Dafny could not be determined."));
        Assert.That(Verify(Silent).Message, Is.EqualTo("The version of Dafny could not be determined."));
        Assert.That(Verify(ErrorOnly).Message, Is.EqualTo("The version of Dafny could not be determined."), "The version is read from the standard output only.");
    }

    [Test]
    public void TestFailureIsNotKept()
    {
        string Fake = Path.Combine(WorkingDirectory, "dafny.cmd");
        Verifier Verifier = new(new VerifierOptions { DafnyPath = Fake, WorkingDirectory = WorkingDirectory });

        VerificationResult First = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);
        File.WriteAllText(Fake, "@dafny %*");
        VerificationResult Second = Verifier.Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First.Status, Is.EqualTo(VerificationStatus.Failed));
        Assert.That(Second.Status, Is.EqualTo(VerificationStatus.Verified), Second.Message);
    }

    [Test]
    public void TestVersionTimeout()
    {
        string Slow = CreateFile("slow.cmd", "@ping -n 30 127.0.0.1 > nul");
        Stopwatch Watch = Stopwatch.StartNew();

        bool IsCompatible = DafnyLocator.TryCheckVersion(Slow, TimeSpan.FromMilliseconds(500), CancellationToken.None, out string Message);
        TimeSpan Elapsed = Watch.Elapsed;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsCompatible, Is.False);
        Assert.That(Message, Is.EqualTo("The version of Dafny could not be determined."));
        Assert.That(Elapsed, Is.LessThan(TimeSpan.FromSeconds(15)), "The method does not wait for the process to exit by itself.");
    }

    [Test]
    public void TestVersionTimeoutKillsProcess()
    {
        string MarkerPath = Path.Combine(WorkingDirectory, "marker.txt");

        // If it is not killed, the script creates the marker file after 2 seconds.
        string Slow = CreateFile("slow.cmd", $"@ping -n 3 127.0.0.1 > nul\r\n@echo done> \"{MarkerPath}\"");

        _ = DafnyLocator.TryCheckVersion(Slow, TimeSpan.FromMilliseconds(500), CancellationToken.None, out _);
        Thread.Sleep(TimeSpan.FromSeconds(5));

        Assert.That(MarkerPath, Does.Not.Exist, "The process and its child processes are killed.");
    }

    [Test]
    public void TestCancelledVersion()
    {
        string Slow = CreateFile("slow.cmd", "@ping -n 30 127.0.0.1 > nul");
        using CancellationTokenSource Source = new(TimeSpan.FromMilliseconds(500));

        Assert.That(() => DafnyLocator.TryLocate(Slow, Source.Token, out _, out _), Throws.InstanceOf<OperationCanceledException>());
    }

    private VerificationResult Verify(string dafnyPath)
        => new Verifier(new VerifierOptions { DafnyPath = dafnyPath, WorkingDirectory = WorkingDirectory }).Verify(Sample.CompilationId, Sample.CreateCodeBase(Sample.VerifiedSource), Sample.NoHeartbeat, CancellationToken.None);

    private string CreateFile(string name, string content = "")
    {
        string FilePath = Path.Combine(WorkingDirectory, name);
        File.WriteAllText(FilePath, content);
        return FilePath;
    }
}
