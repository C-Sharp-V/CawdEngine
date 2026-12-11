namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

[TestFixture]
internal class VerifierOptionsTest
{
    [Test]
    public void TestDefaults()
    {
        VerifierOptions Options = VerifierOptions.Empty;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.DafnyPath, Is.Empty);
        Assert.That(Options.WorkingDirectory, Is.Empty);
        Assert.That(Options.Cores, Is.Zero);
        Assert.That(Options.VerificationTimeLimit, Is.Zero);
        Assert.That(new Verifier(Options).WorkingDirectory, Is.EqualTo(Path.Combine(Path.GetTempPath(), "CSharpV.Cawd.Engine")));
    }

    [Test]
    public void TestValues()
    {
        const string DafnyPath = @"C:\Tools\dafny.exe";
        const string WorkingDirectory = @"C:\Work";

        VerifierOptions Options = new() { DafnyPath = DafnyPath, WorkingDirectory = WorkingDirectory, Cores = 2, VerificationTimeLimit = 10 };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.DafnyPath, Is.EqualTo(DafnyPath));
        Assert.That(Options.WorkingDirectory, Is.EqualTo(WorkingDirectory));
        Assert.That(Options.Cores, Is.EqualTo(2));
        Assert.That(Options.VerificationTimeLimit, Is.EqualTo(10));
        Assert.That(new Verifier(Options).WorkingDirectory, Is.EqualTo(WorkingDirectory));
    }

    [Test]
    public void TestZeroValues()
    {
        VerifierOptions Options = new() { Cores = 0, VerificationTimeLimit = 0 };

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.DafnyPath, Is.Empty);
        Assert.That(Options.WorkingDirectory, Is.Empty);
        Assert.That(Options.Cores, Is.Zero);
        Assert.That(Options.VerificationTimeLimit, Is.Zero);
    }

    [Test]
    public void TestInvalidValues()
    {
        string NullString = Sample.CreateNull<string>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => new VerifierOptions { DafnyPath = NullString }, Throws.ArgumentNullException);
        Assert.That(() => new VerifierOptions { WorkingDirectory = NullString }, Throws.ArgumentNullException);
        Assert.That(() => new VerifierOptions { Cores = -1 }, Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.StartsWith("The number of cores cannot be negative."));
        Assert.That(() => new VerifierOptions { VerificationTimeLimit = -1 }, Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.StartsWith("The verification time limit cannot be negative."));
    }

    [Test]
    public void TestArguments()
    {
        const string LibraryPath = @"C:\Work\CawdFramework-0123456789ABCDEF.doo";

        List<string> Default = DafnyRunner.GetArguments(LibraryPath, VerifierOptions.Empty);
        List<string> WithLimits = DafnyRunner.GetArguments(LibraryPath, new VerifierOptions { Cores = 4, VerificationTimeLimit = 20 });

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Default, Is.EqualTo(["verify", "--type-system-refresh", "--library", LibraryPath, "--json-output", "--show-snippets:false", "@files.rsp"]));
        Assert.That(WithLimits, Is.EqualTo(["verify", "--type-system-refresh", "--library", LibraryPath, "--json-output", "--show-snippets:false", "--cores", "4", "--verification-time-limit", "20", "@files.rsp"]));
    }
}
