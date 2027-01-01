# Contract Analysis With Dafny - Engine - Specifications

This is the specification document for the engine library that is part of the Contract Analysis With Dafny (CAWD) toolchain.

## Summary

This section is informative only. It provides some context.

The CAWD engine is a library that takes a C# code base, translates it to Dafny (using the CAWD translation library), runs the Dafny verifier and remaps the errors it reports to the original C# code.

Its input is a code base as defined by the CAWD interface library, the `CodeBase` record, which the CAWD compiler receives from its clients. Its output is a `VerificationResult` record of the same library, which the CAWD compiler sends back. The result is one of the following:
+ The code base is invalid: a file is missing or has changed, a symbol to verify doesn't exist, or the C# code doesn't compile.
+ The code base uses C# features that the translation doesn't support, listed with their locations.
+ The code base was verified, with the verification errors found, if any, at their locations in the C# source.
+ The verification could not be completed, for example because Dafny is not installed, or because Dafny failed or rejected the generated program.

In all the cases where the translation succeeds or finds unsupported features, the result also lists the symbols that the developer excluded from the verification, and the assemblies whose declarations are trusted, so that a client can tell that the verification of a code base is not complete.

The engine does not run analyzers or source generators: the code produced by source generators is part of the code base. It does not write the summary file of `CodeBase.TriggerFilePath`, and does not truncate the result to fit in a pipe: these are tasks of the CAWD compiler.

## Architecture

The CAWD engine is implemented as a .NET assembly targeting .NET 10.

All types are declared in the `CSharpV.Cawd.Engine` namespace.

The engine references:
+ The CAWD interface library (`CSharpV.Cawd.Interface`), for `CodeBase`, `VerificationResult` and the records they contain.
+ The CAWD translation library (`CSharpV.Cawd.Translation`), which embeds the CAWD framework.
+ Roslyn (`Microsoft.CodeAnalysis.CSharp`), in the version that the translation library supports.

The engine supports Dafny version 4.11, the version that the translation library converts to. Dafny is not part of the engine: it is installed separately, for example as a .NET tool (`dotnet tool install --global dafny`).

## Versioning

This is version 1.0 of the specification.

Future versions of the specification must update the version number as follows:
+ If features are added, only the minor version number is incremented.
+ If existing features are modified or removed, the major version number is incremented, and the minor version number is reset to zero.

## Overall Specifications

The following considerations apply:
+ Unless specified otherwise, all reference types, including `String`, are non-nullable. If a null reference is passed to a public method, the method throws `ArgumentNullException`.
+ Unless specified otherwise, matching two strings is done using ordinal string comparison.
+ Messages written by the engine are in English, and C# diagnostics are formatted with the invariant culture.

All names for parameters or members are provided in PascalCase format for simplicity. This doesn't preclude the actual name casing in the implementation.

## `VerifierOptions` Class

This class is public and only contains properties. All properties are set when an instance is created, and cannot be modified later.

| Name | Type | Comment |
| ---- | ---- | ------- |
| `DafnyPath` | `String` | The path of the Dafny executable. If empty, the default, the engine searches for it (see [Locating Dafny](#locating-dafny)). |
| `WorkingDirectory` | `String` | The directory where the engine writes the framework library and the temporary files of each verification. If empty, the default, it is the `CSharpV.Cawd.Engine` subdirectory of `Path.GetTempPath()`. The engine creates it if it doesn't exist. |
| `Cores` | `int` | The number of cores that Dafny uses for one verification, given with the `--cores` option. If 0, the default, the option is not given and Dafny uses its own default. A negative value throws `ArgumentOutOfRangeException`. |
| `VerificationTimeLimit` | `int` | The limit, in seconds, of the time spent verifying each assertion batch, given with the `--verification-time-limit` option. If 0, the default, the option is not given and Dafny uses its own default (30 seconds in Dafny 4.11). A negative value throws `ArgumentOutOfRangeException`. |

Note: the CAWD compiler can verify several code bases at the same time. The total number of cores used is then up to the number of concurrent verifications times `Cores`, which the compiler can take into account when it chooses its number of threads.

## `Verifier` Class

The `Verifier` class is public. It has one public constructor and one public method, [Verify](#verify-method).

### Constructor

`Verifier(VerifierOptions options)`

The constructor stores the options. It doesn't access the disk or start any process: Dafny is located, and the framework library is written, by the first call of `Verify` that needs them.

### Thread Safety

`Verify` can be called concurrently on the same instance, from any thread. Each call uses its own translator and its own temporary files. The state shared by the calls, which is the location of Dafny and the path of the framework library, is initialized once, in a thread-safe way.

### `Verify` Method

`VerificationResult Verify(long compilationId, CodeBase codeBase, Action heartbeat, CancellationToken cancellationToken)`
+ `compilationId`: the compilation ID copied to `VerificationResult.CompilationId`. The engine doesn't interpret it.
+ `codeBase`: the code base to verify.
+ `heartbeat`: a callback that the engine calls regularly to signal that it is still running (see [Heartbeat](#heartbeat)).
+ `cancellationToken`: the token that cancels the verification (see [Cancellation](#cancellation)).

The method performs the steps below, in this order. A step that ends the verification returns a result with the status it gives, and the following steps are not performed. In every result:
+ `CompilationId` is `compilationId`.
+ `Message` is empty, unless the status is `InvalidCodeBase` or `Failed`.
+ `IsTruncated` is `false`.
+ `Diagnostics`, `UnverifiedSymbols` and `TrustedAssemblies` are empty, unless the step says otherwise.

The method throws `ArgumentNullException` if `codeBase` or `heartbeat` is `null`, and `OperationCanceledException` if the verification is cancelled, through `cancellationToken` or by `heartbeat` (see [Cancellation](#cancellation)). It doesn't throw for an invalid code base, an unsupported feature or a failure of Dafny: they are reported in the result. An exception thrown by the translation library, other than `OperationCanceledException`, is reported as a failure (see [Translation](#translation)).

## Operations

### Locating Dafny

If `VerifierOptions.DafnyPath` is not empty, it is the path of Dafny. Otherwise, the engine searches the directories of the `PATH` environment variable, in order, for `dafny.exe` on Windows and `dafny` on other systems. The .NET global tools directory, where `dotnet tool install --global dafny` puts Dafny, is usually in `PATH`.

Note: the CAWD compiler inherits the environment of the client that started it, such as an MSBuild build or Visual Studio, and the `PATH` it searches is the one of that client. If the clients of a user have different `PATH` values, Dafny can be found or not depending on which client started the compiler. Setting `DafnyPath` avoids this dependency.

The engine then runs `dafny --version` and reads the first line of its standard output, such as `4.11.0+fcb2042d6d043a2634f0854338c08feeaaaf4ae2`. The version is the part before the first `+`, parsed as a `System.Version`. Dafny is compatible if the major number of the version is 4 and its minor number is 11, whatever its build number, since the translation targets Dafny 4.11.

The step fails if Dafny is not found, if it doesn't start, if it doesn't exit within 60 seconds, or if its version can't be parsed or is not compatible. The engine then returns the `Failed` status, with one of these messages:
+ `Dafny was not found. Install Dafny 4.11, for example with 'dotnet tool install --global dafny --version 4.11.0'.`
+ `Dafny could not be started: <<reason>>.`
+ `The version of Dafny could not be determined.`
+ `Dafny version <<version>> is not supported: install Dafny 4.11.`

A successful result is kept by the `Verifier` instance, and later calls don't repeat this step. A failure is not kept: the next call tries again, so that a user can install Dafny without restarting the CAWD compiler.

### Building the Compilations

The engine converts the code base to Roslyn compilations, one per element of `CodeBase.Projects`, in the same order. If this step fails, the engine returns the `InvalidCodeBase` status, with a message that gives the reason, and `ProjectData.ProjectFilePath` when the reason concerns a project.

**Projects.** `CodeBase.Projects` must not be empty. Each `ProjectReferenceData.ProjectIndex` must be a valid index of `CodeBase.Projects`, other than the index of the referencing project, and the project references must not form a cycle. A compilation is created after the compilations of the projects it references.

**Sources.** For each `SourceFile`:
+ If `Text` is not `null`, it is the content of the syntax tree.
+ Otherwise, the file at `FilePath` is read with `SourceText.From`, from a stream and with no encoding given, so that it is decoded as Roslyn decodes it for the client, including when it has no byte order mark and is not valid UTF-8. The step fails if the file can't be read, or if `SourceFile.ComputeChecksum` of its text (`SourceText.ToString()`) differs from `Checksum`: the file has changed since the client sent the code base.

Each content is parsed with `CSharpSyntaxTree.ParseText`, with `FilePath` as its path and the parse options built from `ParseOptionsData`: its `LanguageVersion`, `DocumentationMode` and `PreprocessorSymbols`, `SourceCodeKind.Regular`, and its `Features`.

The engine doesn't check `LanguageVersion`. A client can use a later version of Roslyn than the engine, and send a language version that the Roslyn of the engine doesn't know. The code base is still parsed with it: in most cases the code doesn't use the features of this version and is verified normally. Otherwise, Roslyn reports the version as a C# error (`CS8192`, `Provided language version is unsupported or invalid`), see C# errors below, or the translation reports the features it doesn't support.

The engine doesn't check the values of the other enums of the options either, such as `DocumentationMode`, `OutputKind`, `Platform` or `ReportDiagnostic`, for the same reason. If Roslyn rejects a value by reporting a C# error, it is handled as specified in C# errors below. If Roslyn rejects it by throwing an exception when the options or the compilation are created, the step fails, with the message `The options of the project are not supported: <<message>>`, where *message* is the message of the exception.

**References.** For each `MetadataReferenceData`, a reference is created with `MetadataReference.CreateFromFile`, with its `Aliases` and `EmbedInteropTypes`. The step fails if the file doesn't exist or is not a valid assembly. For each `ProjectReferenceData`, the reference is the compilation of the referenced project, converted with `Compilation.ToMetadataReference`, with its `Aliases`.

**Compilation.** The compilation is created with `CSharpCompilation.Create`, with `AssemblyName`, the syntax trees in the order of `SourceFiles`, the references, and the compilation options built from `CompilationOptionsData`: its `OutputKind`, `NullableContextOptions`, `AllowUnsafe`, `CheckOverflow`, `Platform`, `GeneralDiagnosticOption` and `SpecificDiagnosticOptions`.

**Assembly identities.** Two compilations must not have assemblies with the same name, compared case-insensitively, and the same version: the translation library rejects such a list. The step fails otherwise.

**C# errors.** The engine gets the diagnostics of each compilation with `Compilation.GetDiagnostics`. If any of them has the `Error` severity, after the options of the compilation are applied, and is not a warning treated as an error (`Diagnostic.IsWarningAsError` is `false`), the engine returns the `InvalidCodeBase` status with the message `The C# code doesn't compile.`, and `Diagnostics` lists these errors:
+ `Id` is the identifier of the diagnostic, such as `CS0103`.
+ `Severity` is `Error`.
+ `Message` is the message of the diagnostic, formatted with the invariant culture.
+ `Location` is the location of the diagnostic (see [Locations](#locations)), and `RelatedLocations` is empty.

Warnings, including warnings treated as errors, are not reported and don't stop the verification. The verification doesn't need warnings to be fatal, and the options of a compilation can differ from those the C# compiler used: the editorconfig files of a project can change the severity of a warning, for example to suppress it in a project that treats warnings as errors, and the code base doesn't contain these files. A warning treated as an error would then make a code base that compiles look invalid.

Note: loading the metadata references is a large part of the time of this step, and their files rarely change between two verifications. An implementation may keep the references it created between calls, as long as it creates them again when the file has changed, for example by comparing its size and last write time.

### Resolving the Symbols

The symbols to translate are obtained from `CodeBase.SymbolIds`:
+ If it is not empty, each ID is resolved with `DocumentationCommentId.GetFirstSymbolForDeclarationId`, in each compilation in the order of `CodeBase.Projects`, and the first symbol found that is a type declared in the source of that compilation is kept. The step fails if an ID is not resolved, with the `InvalidCodeBase` status and the message `The symbol <<id>> was not found.`
+ If it is empty, the symbols are all the named types declared in the source of the compilations, including nested types at any depth, since the translation of a type doesn't translate the types nested in it, but excluding the types that are implicitly declared, such as the class of top-level statements, and the extension blocks, which Roslyn sees as types nested in a static class, but whose members are translated with this class. They are listed in the order of the compilations, and each type is listed once, even if it has several partial declarations.

The translation library itself skips the embedded and generated types, and translates the dependencies of the listed types.

### Translation

The engine writes the framework library if it is not already written (see [Framework Library](#framework-library)).

It then creates a translator with `TranslatorFactory.Create`, with the following options:
+ `NativeIntegerSize` is `Bits64`. The verification step always assumes the target platform is 64-bit.
+ `Heartbeat` is a callback that ignores its argument, calls `heartbeat`, then calls `cancellationToken.ThrowIfCancellationRequested()`, so that the translation is abandoned when the verification is cancelled, whether `heartbeat` throws `OperationCanceledException` or the token is cancelled (see [Cancellation](#cancellation)). The translation library doesn't catch the exceptions of its callback, and throws them to the engine unchanged.

It calls `Translator.Translate` with the compilations, in the order of `CodeBase.Projects`, and the symbols.

If `Translate` throws an exception that comes from `heartbeat`, the engine handles it as specified in the [Heartbeat](#heartbeat) section. If `TranslatorFactory.Create` or `Translate` throws another exception, other than `OperationCanceledException`, the engine returns the `Failed` status, with the message `The translation failed: <<message>>`, where *message* is the message of the exception. This happens when the translation library is not packaged correctly, for example when the contract catalog loaded is not the one the framework was built with.

If the status of the translation is `Unsupported`, the engine returns the `Unsupported` status, with:
+ `Diagnostics`: one diagnostic for each element of `UnsupportedFeatures`, in the same order. `Id` is the identifier of the code, `CAWD` followed by the value of `Code` in four decimal digits, such as `CAWD4002`. `Severity` is `Error`. `Message` is the `Message` of the element, without the identifier and the `: ` that follow it, since a client displays the identifier separately. `Location` is the location of the element (see [Locations](#locations)), and `RelatedLocations` is empty.
+ `UnverifiedSymbols`: the `UnverifiedSymbols` of the translation result (see [Unverified Symbols and Trusted Assemblies](#unverified-symbols-and-trusted-assemblies)).

Otherwise, the translation is successful, and the engine continues with the next step.

### Framework Library

The framework library is the content of the stream returned by `Translator.OpenFrameworkLibrary`. The engine writes it once per `Verifier` instance, in `WorkingDirectory`, to a file named `CawdFramework-<<hash>>.doo`, where *hash* is the first 8 bytes of the SHA-256 hash of the content, in upper-case hexadecimal. Since the name depends on the content, a file written by another instance, or by another process, for the same version of the translation library can be reused as is: if the file already exists with this name, it is not written again.

The file is written to a temporary file in the same directory, then renamed, so that another process never sees a partial file. If the rename fails because the file already exists, the existing file is used.

If the file can't be written, the engine returns the `Failed` status, with the message `The framework library could not be written: <<reason>>.`

The framework library is not deleted at the end of a verification.

### Writing the Dafny Files

The engine creates a run directory, a new subdirectory of `WorkingDirectory` with a unique name, such as a new GUID. It writes there:
+ Each `DafnyFile` of the translation result, under its `Name`, encoded with UTF-8 without byte order mark. The engine calls `heartbeat` after each file, and checks the cancellation token.
+ A response file, `files.rsp`, that lists the names of these files, one per line, each between double quotes.

If a file can't be written, the engine returns the `Failed` status, with the message `The Dafny files could not be written: <<reason>>.`

### Running Dafny

The engine starts Dafny with the run directory as its working directory, and the following arguments:
+ `verify`: verification only, Dafny doesn't compile the program.
+ `--type-system-refresh`: required by the translation (see the CAWD Framework section of the translation library specification).
+ `--library "<<path>>"`: the full path of the framework library.
+ `--json-output`: the diagnostics are written to the standard output as JSON (see [Reading the Dafny Output](#reading-the-dafny-output)).
+ `--show-snippets:false`: the messages don't include source snippets.
+ `--cores <<n>>` and `--verification-time-limit <<n>>`, if the corresponding option is not 0.
+ `@files.rsp`: the Dafny files to verify, read from the response file.

The engine reads the standard output and the standard error asynchronously, so that Dafny never blocks on a full pipe.

When Dafny is started, the engine starts a timer that calls `heartbeat` every second. It waits until Dafny exits or the verification is cancelled, through `cancellationToken` or by an exception of `heartbeat` called by the timer. If the verification is cancelled, the engine kills Dafny and all its child processes, such as the Z3 solver, and waits for them to exit. It then stops the timer.

If Dafny can't be started, the engine returns the `Failed` status, with the message `Dafny could not be started: <<reason>>.`

### Interpreting the Exit Code

The exit code of Dafny gives the outcome of the run:

| Exit code | Meaning | Status |
| --------- | ------- | ------ |
| 0 | The program was verified, and no error was found. | `Verified` |
| 4 | The program was verified, and errors were found. | `VerificationErrors` |
| 2 | The program has parse, resolution or type errors. | `Failed` |
| 1 | Dafny rejected its command line, for example because a file is missing. | `Failed` |
| Other | Any other failure of Dafny. | `Failed` |

A parse, resolution or type error means that the translation produced a program that Dafny doesn't accept, which is an error of the translation, not of the code base. The engine doesn't report it as a diagnostic of the C# code. The `Message` of a `Failed` status is `Dafny failed with exit code <<code>>: <<detail>>`, where *detail* is the first error message that Dafny reported, with its Dafny file name and line, or the first line of its standard error if there is none, so that the problem can be reported to the developers of the translation.

If the exit code is 4 and no error diagnostic could be read from the output, the engine returns the `Failed` status as for an unknown exit code, rather than a `VerificationErrors` status with no diagnostic.

For the `Verified` and `VerificationErrors` statuses, the result also has the `UnverifiedSymbols` and `TrustedAssemblies` of the translation result (see [Unverified Symbols and Trusted Assemblies](#unverified-symbols-and-trusted-assemblies)), and for `VerificationErrors`, the diagnostics converted as specified in [Mapping the Errors](#mapping-the-errors).

### Cleaning Up

Once Dafny has exited, whether the verification succeeded, failed or was cancelled, the engine deletes the run directory and its content. A failure to delete it is ignored: a later cleanup of the working directory can remove it.

### Reading the Dafny Output

With `--json-output`, Dafny writes one JSON object per line to its standard output. Each object has a `type` property:
+ `diagnostic`: a message of Dafny, described below.
+ `status`: a summary, such as `Dafny program verifier finished with 0 verified, 1 error`. It is ignored.

Lines that are not JSON objects, such as messages that the prover writes directly, are ignored, except for the message of a `Failed` status.

The `value` of a diagnostic has the following properties, used by the engine:
+ `severity`: 1 for an error, 2 for a warning, 3 for an information, and 4 for a hint. Only errors are reported: the warnings and the information messages are about the generated Dafny code, not about the C# code.
+ `source`: the part of Dafny that reports it, such as `Verifier`, `Resolver` or `Parser`.
+ `defaultFormatMessage` and `arguments`: the message, in which `{0}`, `{1}` and so on are replaced by the elements of `arguments`.
+ `location`: the file and the range of the diagnostic. `filename` is the name of the file, and `range.start` and `range.end` each have a `line`, which starts at 1, and a `character`, which starts at 0 and counts UTF-16 code units, as .NET strings do. `pos` is an offset in bytes in the UTF-8 encoding of the file, and is not used.
+ `relatedInformation`: the related locations, each with a `location` and a message given by `defaultFormatMessage` and `arguments`.

Note: these properties were observed in the output of Dafny 4.11, which doesn't document the format of `--json-output`. A test of the engine should check them against the supported version of Dafny.

### Mapping the Errors

Each error diagnostic of Dafny is converted to a `VerificationDiagnostic`:
+ `Id`: `CAWD9001` for a verification error, and `CAWD9002` for an assertion batch whose verification exceeded the time limit or the resource limit.
+ `Severity`: `Error`.
+ `Message`: the message of Dafny, with its identifiers mapped (see [Identifiers](#identifiers)). The message `cannot prove termination; try supplying a decreases clause for the loop` is replaced by `cannot prove that the loop ends; try adding a call to Loop.Decreases at the start of its body, with a value that decreases at each iteration`, since C# has no `decreases` clause.
+ `Location`: the location of Dafny, mapped as specified in [Dafny Locations](#dafny-locations).
+ `RelatedLocations`: one `RelatedLocation` for each element of `relatedInformation`, with its message and location mapped in the same way.

Two diagnostics that have the same `Id`, `Message`, `Location` and `RelatedLocations` after mapping are reported once, since a C# construct translated several times, such as the body of a `do` statement, can give the same error several times. The diagnostics are sorted by `FilePath`, then by the start of `Span`, with diagnostics without a location last, keeping the order of Dafny for equal keys.

#### Dafny Locations

A Dafny location is converted to a `SourceSpan` as follows:
1. The file is the `DafnyFile` of the translation result whose `Name` is the `filename` of the location. If there is none, such as a location in the framework library, or if its `TokenMap` is empty, such as the file of an external type, the location has no counterpart in the C# source, and the result is the empty `SourceSpan` (see [Locations](#locations)).
2. The start and the end of the range are converted to offsets in the `Content` of the file: the offset of the start of the line, where lines are separated by `\n`, `\r\n` or `\r`, plus `character`.
3. The token of the start is the `TokenMapping` whose `DafnySpan` contains the start offset. If there is none, because the offset is on white space, it is the first `TokenMapping` that starts after the offset, or the last one if there is none.
4. The span is the `CSharpSpan` of that token, merged with the `CSharpSpan` of the other tokens whose `DafnySpan` intersects the range and that have the same `CSharpFilePath`, from the smallest start to the largest end, as described in the Token Mapping section of the translation library specification.
5. The result has `CSharpFilePath` as its `FilePath`, the merged span as its `Span`, and the `LinePositionSpan` of that span in the syntax tree of the code base whose path is `CSharpFilePath` as its `LineSpan`.

If the result has no C# counterpart but one of the related locations has one, the diagnostic is still reported, with the empty `SourceSpan` as its `Location`.

#### Identifiers

The Dafny identifiers in a message are replaced by their C# names: each sequence of letters, digits and underscores that is a key of `IdentifiersHashTable` is replaced by the `Source` of its `CSharpIdentifier`. Other text is not changed.

Note: the wording of the messages of Dafny, such as `a postcondition could not be proved on this return path`, is kept in this version, except for the end of a loop. A future version can replace the most frequent messages with wording closer to C#.

### Locations

A Roslyn `Location`, of a C# diagnostic or of an unsupported feature, is converted to a `SourceSpan` as follows:
+ If it is in a syntax tree, `FilePath` is the path of the tree, `Span` is `Location.SourceSpan`, and `LineSpan` is the span of `Location.GetLineSpan()`.
+ Otherwise, such as `Location.None`, it is the empty `SourceSpan`: `FilePath` is empty, `Span` is `default(TextSpan)`, and `LineSpan` is `default(LinePositionSpan)`.

### Unverified Symbols and Trusted Assemblies

The `UnverifiedSymbols` of the result are the `UnverifiedSymbols` of the translation result, in the same order: `Name` and `Description` are copied, and `Location` is converted as specified in [Locations](#locations).

The `TrustedAssemblies` of the result are the `TrustedAssemblies` of the translation result, in the same order, with their `Name`, `Version` and `ContractVersion`. They are only given when the translation is successful, since the translation library leaves them undefined otherwise.

### Heartbeat

The engine calls `heartbeat`:
+ After each syntax tree is parsed, and after the diagnostics of each compilation are obtained.
+ Each time the translation calls its `Heartbeat` callback.
+ After each Dafny file is written.
+ Every second while Dafny runs.

The callback has the same requirements as the `Heartbeat` callback of the translation library:
+ It must only perform fast operations, such as setting a flag, or restarting a stopwatch.
+ It must not throw, with one exception: it can throw `OperationCanceledException`, or a type derived from it, to cancel the verification, for example with `CancellationToken.ThrowIfCancellationRequested`.

The engine doesn't catch the exceptions the callback throws to ignore them, cancellation or not: the exception ends the verification, the engine cleans up as for a cancellation (see [Cancellation](#cancellation)), and `Verify` throws the exception to its caller unchanged. No `VerificationResult` is returned. In particular, an exception of the callback that the translation throws back to the engine is never reported as a failure of the translation, whatever its type.

While Dafny runs, the callback is called from a thread of the thread pool, not from the thread that called `Verify`. An exception it throws there doesn't propagate on that thread: the engine catches it, kills Dafny as for a cancellation, and throws it from `Verify`, on the thread that called it, with its original stack trace, for example with `ExceptionDispatchInfo`. After an exception, the engine doesn't call the callback again for the same call of `Verify`. The engine never calls it concurrently with itself for the same call of `Verify`.

Note: the callback tells the CAWD compiler that the verification is making progress. The compiler doesn't write to its client in the callback: it sends `Busy` notifications from its own thread, at the interval given by `Constants.BusyInterval` of the CAWD interface, only when the callback was called since the previous notification. The compiler doesn't compensate for an engine that reports activity too rarely, and a client treats a verification for which the notifications stop as no longer progressing. The engine must therefore call `heartbeat` often enough that no step goes without a call for much longer than `BusyInterval`: the CAWD builder, for example, abandons a verification after 10 times `BusyInterval` without a notification.

### Cancellation

A verification can be cancelled in two ways, which the engine handles the same way:
+ Through `cancellationToken`.
+ By `heartbeat`, which throws `OperationCanceledException` (see [Heartbeat](#heartbeat)). This lets a client that already checks a condition in its callback, such as a time limit measured with a stopwatch, cancel without creating a `CancellationTokenSource`.

The engine checks `cancellationToken`:
+ Before each step.
+ While building the compilations, through the cancellation token of the Roslyn methods that accept one.
+ During the translation, through its `Heartbeat` callback, which throws `OperationCanceledException` when cancellation is requested. The translation library passes this exception to its caller.
+ After each Dafny file is written.
+ While Dafny runs, in which case Dafny is killed (see [Running Dafny](#running-dafny)).

A cancellation by `heartbeat` takes effect at the next call of the callback, which happens at least every second while Dafny runs.

When the verification is cancelled, the engine cleans up (see [Cleaning Up](#cleaning-up)) and throws `OperationCanceledException`: the one thrown by `heartbeat`, unchanged, or the one for `cancellationToken`.
