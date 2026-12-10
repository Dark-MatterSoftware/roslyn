// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Build.Framework;
using Microsoft.CodeAnalysis.BuildTasks.UnitTests.TestUtilities;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Test.Utilities;
using Microsoft.CodeAnalysis.VisualBasic;
using Roslyn.Test.Utilities;
using Xunit;

namespace Microsoft.CodeAnalysis.BuildTasks.UnitTests
{
    /// <summary>
    /// ExpandResponseFilesInCommandLineArgs (IDE-3C-H3-D2-F2). The oracle is the compiler's own command-line parser:
    /// the original arguments (with '@' arguments, which the parser expands) and the expanded arguments must give the
    /// same options, sources, references and diagnostics, except the documented differences checked here.
    /// </summary>
    public sealed class DesignTimeResponseFileExpansionTests : TestBase
    {
        private readonly string _projectDirectory;

        public DesignTimeResponseFileExpansionTests()
        {
            _projectDirectory = Temp.CreateDirectory().Path;
        }

        public enum Language { CSharp, VisualBasic }

        private string WriteFile(string relativePath, string content, Encoding? encoding = null)
        {
            var path = Path.Combine(_projectDirectory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, encoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        private ManagedCompiler CreateTask(Language language, string? nullable, params string[] responseFiles)
        {
            ManagedCompiler task = language == Language.CSharp
                ? new Csc { Nullable = nullable, LangVersion = "latest" }
                : new Vbc { Nullable = nullable, LangVersion = "vbnext", OptionInfer = true, RootNamespace = "P" };
            task.Sources = MSBuildUtil.CreateTaskItems(language == Language.CSharp ? "Program.cs" : "Program.vb");
            task.TargetType = "library";
            task.OutputAssembly = MSBuildUtil.CreateTaskItem(Path.Combine("obj", "P.dll"));
            task.DefineConstants = "TRACE";
            if (responseFiles.Length > 0)
            {
                task.ResponseFiles = MSBuildUtil.CreateTaskItems(responseFiles);
            }

            return task;
        }

        private (string[] Arguments, MockEngine Engine) Run(ManagedCompiler task, bool expand, bool skipCompilerExecution = true)
        {
            var engine = new MockEngine();
            task.BuildEngine = engine;
            task.TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(_projectDirectory);
            task.ProvideCommandLineArgs = true;
            task.SkipCompilerExecution = skipCompilerExecution;
            task.ExpandResponseFilesInCommandLineArgs = expand;
            task.ExecuteTool(Path.Combine(_projectDirectory, "no-such-tool", "tool.exe"), task.GenerateResponseFileContents(), "", new TestableCompilerServerLogger());
            return (task.CommandLineArgs!.Select(i => i.ItemSpec).ToArray(), engine);
        }

        private static CommandLineArguments Parse(Language language, IEnumerable<string> arguments, string baseDirectory) =>
            language == Language.CSharp
                ? CSharpCommandLineParser.Default.Parse(arguments, baseDirectory, sdkDirectory: null)
                : VisualBasicCommandLineParser.Default.Parse(arguments, baseDirectory, sdkDirectory: null);

        private static bool IsNoConfigInResponseFileWarning(Diagnostic d) => d.Id is "CS2023" or "BC2025";

        /// <summary>
        /// Asserts that the compiler parses <paramref name="expanded"/> as it parses <paramref name="original"/>, apart from
        /// the documented differences: the warning for a /noconfig inside a response file (the expanded list no longer
        /// contains it), and for VB the response file directories the compiler adds to ReferencePaths.
        /// </summary>
        private void AssertEquivalent(Language language, string[] original, string[] expanded, bool expectNoConfigWarning = false)
        {
            Assert.DoesNotContain(expanded, a => a.TrimEnd().StartsWith("@", StringComparison.Ordinal));
            var before = Parse(language, original, _projectDirectory);
            var after = Parse(language, expanded, _projectDirectory);

            Assert.Equal(before.CompilationOptions, after.CompilationOptions);
            Assert.Equal(before.ParseOptions, after.ParseOptions);
            Assert.Equal(before.EmitOptions, after.EmitOptions);
            AssertEx.Equal(before.SourceFiles.Select(f => f.Path), after.SourceFiles.Select(f => f.Path));
            AssertEx.Equal(before.MetadataReferences.Select(r => r.Reference + "|" + string.Join(",", r.Properties.Aliases) + "|" + r.Properties.EmbedInteropTypes), after.MetadataReferences.Select(r => r.Reference + "|" + string.Join(",", r.Properties.Aliases) + "|" + r.Properties.EmbedInteropTypes));
            AssertEx.Equal(before.AnalyzerReferences.Select(r => r.FilePath), after.AnalyzerReferences.Select(r => r.FilePath));
            AssertEx.Equal(before.AdditionalFiles.Select(f => f.Path), after.AdditionalFiles.Select(f => f.Path));
            AssertEx.Equal(before.AnalyzerConfigPaths, after.AnalyzerConfigPaths);
            AssertEx.Equal(before.EmbeddedFiles.Select(f => f.Path), after.EmbeddedFiles.Select(f => f.Path));
            Assert.Equal(before.ManifestResourceArguments.Length, after.ManifestResourceArguments.Length);
            Assert.Equal(before.OutputFileName, after.OutputFileName);
            Assert.Equal(before.OutputDirectory, after.OutputDirectory);
            Assert.Equal(before.PdbPath, after.PdbPath);
            Assert.Equal(before.Encoding?.WebName, after.Encoding?.WebName);
            Assert.Equal(before.ChecksumAlgorithm, after.ChecksumAlgorithm);
            Assert.Equal(before.Utf8Output, after.Utf8Output);
            Assert.Equal(before.NoWin32Manifest, after.NoWin32Manifest);
            Assert.Equal(before.Win32ResourceFile, after.Win32ResourceFile);
            Assert.Equal(before.ErrorLogOptions?.Path, after.ErrorLogOptions?.Path);
            Assert.Equal(before.DisplayLogo, after.DisplayLogo);
            AssertEx.Equal(before.KeyFileSearchPaths, after.KeyFileSearchPaths);

            var responseFileDirectories = language == Language.VisualBasic
                ? before.ReferencePaths.Except(after.ReferencePaths).ToArray()
                : Array.Empty<string>();
            AssertEx.Equal(before.ReferencePaths.Except(responseFileDirectories), after.ReferencePaths);
            Assert.Empty(after.ReferencePaths.Except(before.ReferencePaths));

            var beforeDiagnostics = before.Errors.Where(d => !IsNoConfigInResponseFileWarning(d)).Select(d => d.ToString()).ToArray();
            var afterDiagnostics = after.Errors.Select(d => d.ToString()).ToArray();
            AssertEx.Equal(beforeDiagnostics, afterDiagnostics);
            Assert.DoesNotContain(after.Errors, IsNoConfigInResponseFileWarning);
            Assert.Equal(expectNoConfigWarning, before.Errors.Any(IsNoConfigInResponseFileWarning));
        }

        private DesignTimeResponseFileExpander CreateExpander(List<string> messages) =>
            new DesignTimeResponseFileExpander(_projectDirectory, DesignTimeResponseFileExpander.OpenResponseFile, (name, args) => messages.Add(name + ":" + string.Join("|", args)));

        [Theory, CombinatorialData]
        public void OracleDetectsDroppedAndReorderedArguments(Language language)
        {
            // The equivalence oracle itself: it must reject a lost option and a changed source order.
            WriteFile("opts.rsp", "/nullable:enable /define:X" + Environment.NewLine + "b.x");
            var original = new[] { "a.x", "@opts.rsp" };
            Assert.ThrowsAny<Exception>(() => AssertEquivalent(language, original, new[] { "a.x", "/define:X", "b.x" }));
            Assert.ThrowsAny<Exception>(() => AssertEquivalent(language, original, new[] { "b.x", "/nullable:enable", "/define:X", "a.x" }));
            AssertEquivalent(language, original, new[] { "a.x", "/nullable:enable", "/define:X", "b.x" });
        }

        // ---- Opt-in and design-time scope -------------------------------------------------------------------------------

        [Theory, CombinatorialData]
        public void OffByDefaultAndWhenNotOptedIn(Language language)
        {
            WriteFile("nullable.rsp", "/nullable:enable");
            var task = CreateTask(language, nullable: null, "nullable.rsp");
            Assert.False(task.ExpandResponseFilesInCommandLineArgs);
            var (arguments, _) = Run(task, expand: false);
            Assert.Equal("@nullable.rsp", arguments.Last());
            Assert.DoesNotContain("/nullable:enable", arguments);
        }

        [Theory, CombinatorialData]
        public void OptedInExpandsInPlace(Language language)
        {
            WriteFile("nullable.rsp", "/nullable:enable");
            var (original, _) = Run(CreateTask(language, nullable: null, "nullable.rsp"), expand: false);
            var (expanded, engine) = Run(CreateTask(language, nullable: null, "nullable.rsp"), expand: true);
            AssertEx.Equal(original.Take(original.Length - 1).Append("/nullable:enable"), expanded);
            AssertEquivalent(language, original, expanded);
            Assert.DoesNotContain("DesignTimeResponseFileExpansion", engine.Log);
        }

        [Theory, CombinatorialData]
        public void RealBuildKeepsTheResponseFileArguments(Language language)
        {
            // SkipCompilerExecution=false: the task runs the compiler (here a tool path that does not exist), and
            // CommandLineArgs and the response file contents are those of an ordinary build.
            WriteFile("nullable.rsp", "/nullable:enable");
            var plain = CreateTask(language, nullable: "disable", "nullable.rsp");
            var optedIn = CreateTask(language, nullable: "disable", "nullable.rsp");
            Assert.Equal(plain.GenerateResponseFileContents(), optedIn.GenerateResponseFileContents());
            var (plainArguments, _) = Run(plain, expand: false, skipCompilerExecution: false);
            var (optedInArguments, _) = Run(optedIn, expand: true, skipCompilerExecution: false);
            AssertEx.Equal(plainArguments, optedInArguments);
            Assert.Equal("@nullable.rsp", optedInArguments.Last());
        }

        [Theory, CombinatorialData]
        public void ProvideCommandLineArgsOffProducesNothing(Language language)
        {
            WriteFile("nullable.rsp", "/nullable:enable");
            var task = CreateTask(language, nullable: null, "nullable.rsp");
            task.BuildEngine = new MockEngine();
            task.TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(_projectDirectory);
            task.SkipCompilerExecution = true;
            task.ExpandResponseFilesInCommandLineArgs = true;
            task.ExecuteTool("tool.exe", task.GenerateResponseFileContents(), "", new TestableCompilerServerLogger());
            Assert.Null(task.CommandLineArgs);
        }

        [Theory, CombinatorialData]
        public void PropertyOnlyIsUnchanged(Language language, [CombinatorialValues("enable", "disable", "warnings", "annotations")] string nullable)
        {
            var (original, _) = Run(CreateTask(language, nullable), expand: false);
            var (expanded, _) = Run(CreateTask(language, nullable), expand: true);
            AssertEx.Equal(original, expanded);
        }

        // ---- Nullable and other options: the compiler's precedence ------------------------------------------------------

        [Theory, CombinatorialData]
        public void ResponseFileOnlyAllNullableModes(Language language, [CombinatorialValues("enable", "disable", "warnings", "annotations")] string nullable)
        {
            WriteFile("nullable.rsp", "/nullable:" + nullable);
            var (original, _) = Run(CreateTask(language, nullable: null, "nullable.rsp"), expand: false);
            var (expanded, _) = Run(CreateTask(language, nullable: null, "nullable.rsp"), expand: true);
            AssertEquivalent(language, original, expanded);
            Assert.Equal(Parse(language, original, _projectDirectory).CompilationOptions.NullableContextOptions, Parse(language, expanded, _projectDirectory).CompilationOptions.NullableContextOptions);
        }

        [Theory, CombinatorialData]
        public void PropertyAndResponseFileConflict(Language language, [CombinatorialValues("enable", "disable", "warnings", "annotations")] string property, [CombinatorialValues("enable", "disable", "warnings", "annotations")] string responseFile)
        {
            WriteFile("nullable.rsp", "/nullable:" + responseFile);
            var (original, _) = Run(CreateTask(language, property, "nullable.rsp"), expand: false);
            var (expanded, _) = Run(CreateTask(language, property, "nullable.rsp"), expand: true);
            AssertEquivalent(language, original, expanded);
        }

        [Theory, CombinatorialData]
        public void ConflictInBothOrders(Language language, bool responseFileFirst)
        {
            WriteFile("options.rsp", "/nullable:enable /define:FROM_RSP /warnaserror+");
            var original = responseFileFirst
                ? new[] { "@options.rsp", "/nullable:disable", "/warnaserror-", "Program.x" }
                : new[] { "/nullable:disable", "/warnaserror-", "@options.rsp", "Program.x" };
            var messages = new List<string>();
            var expanded = CreateExpander(messages).Expand(original.ToList()).ToArray();
            Assert.Empty(messages);
            AssertEquivalent(language, original, expanded);
            var expected = responseFileFirst ? NullableContextOptions.Disable : NullableContextOptions.Enable;
            Assert.Equal(expected, Parse(language, expanded, _projectDirectory).CompilationOptions.NullableContextOptions);
        }

        [Theory, CombinatorialData]
        public void NonNullableOptions(Language language)
        {
            WriteFile("options.rsp", language == Language.CSharp
                ? "/define:A;B /unsafe+ /checked+ /warn:2 /nowarn:CS0168 /optimize+ /deterministic+ /langversion:12 /features:strict"
                : "/define:A=1,B=\"x y\" /optionstrict+ /optioncompare:text /removeintchecks+ /nowarn:42016 /optimize+ /langversion:17.13 /imports:System.Text");
            var (original, _) = Run(CreateTask(language, nullable: null, "options.rsp"), expand: false);
            var (expanded, _) = Run(CreateTask(language, nullable: null, "options.rsp"), expand: true);
            AssertEquivalent(language, original, expanded);
        }

        [Fact]
        public void VisualBasic1713AndVbNext()
        {
            foreach (var langVersion in new[] { "17.13", "vbnext" })
            {
                WriteFile("lang.rsp", "/langversion:" + langVersion + " /nullable:enable");
                var original = new[] { "/optioninfer+", "@lang.rsp", "Program.vb" };
                var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
                AssertEquivalent(Language.VisualBasic, original, expanded);
            }
        }

        // ---- Paths ---------------------------------------------------------------------------------------------------------

        [Theory, CombinatorialData]
        public void RelativeAbsoluteAndSpacedPaths(Language language)
        {
            var absolute = WriteFile(Path.Combine("abs dir", "a.rsp"), "/define:ABS");
            WriteFile(Path.Combine("rsp files", "spaced.rsp"), "/define:SPACED");
            WriteFile(Path.Combine("sub", "rel.rsp"), "/define:REL");
            WriteFile("dot.rsp", "/define:DOT");
            var original = new[]
            {
                "@" + absolute,
                "@\"rsp files" + Path.DirectorySeparatorChar + "spaced.rsp\"",
                "@sub" + Path.DirectorySeparatorChar + "rel.rsp",
                "@." + Path.DirectorySeparatorChar + "dot.rsp",
                "@sub" + Path.DirectorySeparatorChar + ".." + Path.DirectorySeparatorChar + "dot.rsp",
                "Program.x",
            };
            var messages = new List<string>();
            var expanded = CreateExpander(messages).Expand(original.ToList()).ToArray();
            Assert.Empty(messages);
            AssertEx.Equal(new[] { "/define:ABS", "/define:SPACED", "/define:REL", "/define:DOT", "/define:DOT", "Program.x" }, expanded);
            AssertEquivalent(language, original, expanded);
        }

        [Theory, CombinatorialData]
        public void NestedFilesResolveAgainstTheBaseDirectoryLikeTheCompiler(Language language)
        {
            // The compiler resolves a nested '@' path against the base directory, not the directory of the outer file.
            WriteFile(Path.Combine("sub", "outer.rsp"), "/define:OUTER" + Environment.NewLine + "@inner.rsp" + Environment.NewLine + "/define:AFTER");
            WriteFile("inner.rsp", "/define:INNER");
            WriteFile(Path.Combine("sub", "inner.rsp"), "/define:WRONG");
            var original = new[] { "@sub" + Path.DirectorySeparatorChar + "outer.rsp", "Program.x" };
            var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
            AssertEx.Equal(new[] { "/define:OUTER", "/define:INNER", "/define:AFTER", "Program.x" }, expanded);
            AssertEquivalent(language, original, expanded);
        }

        [Theory, CombinatorialData]
        public void RepeatedAndDiamondFilesExpandEachTime(Language language)
        {
            WriteFile("leaf.rsp", "/define:LEAF");
            WriteFile("left.rsp", "@leaf.rsp /define:LEFT");
            WriteFile("right.rsp", "@leaf.rsp /define:RIGHT");
            WriteFile("top.rsp", "@left.rsp @right.rsp");
            var original = new[] { "@top.rsp", "@leaf.rsp", "@leaf.rsp", "Program.x" };
            var messages = new List<string>();
            var expanded = CreateExpander(messages).Expand(original.ToList()).ToArray();
            Assert.Empty(messages);
            AssertEx.Equal(new[] { "/define:LEAF", "/define:LEFT", "/define:LEAF", "/define:RIGHT", "/define:LEAF", "/define:LEAF", "Program.x" }, expanded);
            AssertEquivalent(language, original, expanded);
        }

        [Fact]
        public void CyclesAreNotExpanded()
        {
            // The compiler has no cycle detection (it would recurse until the stack overflows); the expander keeps the
            // top-level argument unchanged and reports why. Other arguments are still expanded.
            WriteFile("self.rsp", "/define:A @self.rsp");
            WriteFile("a.rsp", "/define:A @b.rsp");
            WriteFile("b.rsp", "/define:B @A.RSP");
            WriteFile("ok.rsp", "/define:OK");
            var messages = new List<string>();
            var original = new List<string> { "@self.rsp", "@a.rsp", "@ok.rsp" };
            var expanded = CreateExpander(messages).Expand(original);
            if (ExecutionConditionUtil.IsWindows)
            {
                AssertEx.Equal(new[] { "@self.rsp", "@a.rsp", "/define:OK" }, expanded);
                Assert.Equal(2, messages.Count);
                Assert.All(messages, m => Assert.StartsWith(DesignTimeResponseFileExpander.CycleMessage + ":", m));
            }
            else
            {
                // Case-sensitive paths: "A.RSP" is a different (missing) file, so a.rsp is unreadable rather than cyclic.
                AssertEx.Equal(new[] { "@self.rsp", "@a.rsp", "/define:OK" }, expanded);
                Assert.StartsWith(DesignTimeResponseFileExpander.CycleMessage + ":", messages[0]);
                Assert.StartsWith(DesignTimeResponseFileExpander.UnreadableMessage + ":", messages[1]);
            }
        }

        [Theory, CombinatorialData]
        public void MissingAndUnreadableFilesKeepTheArgument(Language language)
        {
            WriteFile("outer.rsp", "/define:OUTER @missing-nested.rsp");
            Directory.CreateDirectory(Path.Combine(_projectDirectory, "dir.rsp"));
            var locked = WriteFile("locked.rsp", "/define:LOCKED");
            using var exclusive = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);
            var messages = new List<string>();
            var original = new List<string> { "@missing.rsp", "@outer.rsp", "@dir.rsp", "@locked.rsp", "/define:KEEP" };
            var expanded = CreateExpander(messages).Expand(original);
            AssertEx.Equal(original, expanded);
            Assert.Equal(ExecutionConditionUtil.IsWindows ? 4 : 3, messages.Count(m => m.StartsWith(DesignTimeResponseFileExpander.UnreadableMessage + ":", StringComparison.Ordinal)));
            _ = language;
        }

        [Fact]
        public void UnresolvablePathsKeepTheArgument()
        {
            var messages = new List<string>();
            var original = new List<string> { "@", "@\"\"", "@   ", "@C:relative.rsp" };
            var expanded = CreateExpander(messages).Expand(original);
            AssertEx.Equal(original, expanded);
            var expectedResolutionFailures = ExecutionConditionUtil.IsWindows ? 4 : 3;
            Assert.Equal(expectedResolutionFailures, messages.Count(m => m.StartsWith(DesignTimeResponseFileExpander.PathNotResolvedMessage + ":", StringComparison.Ordinal)));
        }

        [ConditionalFact(typeof(WindowsOnly))]
        public void RootRelativePathResolvesAgainstTheBaseDirectoryRoot()
        {
            var path = WriteFile("rooted.rsp", "/define:ROOTED");
            var rootRelative = "@" + path.Substring(2);
            var expanded = CreateExpander(new List<string>()).Expand(new List<string> { rootRelative, "Program.cs" }).ToArray();
            AssertEx.Equal(new[] { "/define:ROOTED", "Program.cs" }, expanded);
            AssertEquivalent(Language.CSharp, new[] { rootRelative, "Program.cs" }, expanded);
        }

        // ---- Contents ------------------------------------------------------------------------------------------------------

        [Theory, CombinatorialData]
        public void EncodingsLikeTheCompiler(Language language, [CombinatorialValues("utf8", "utf8bom", "utf16le", "utf16be")] string encodingName)
        {
            Encoding encoding = encodingName switch
            {
                "utf8" => new UTF8Encoding(false),
                "utf8bom" => new UTF8Encoding(true),
                "utf16le" => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
                _ => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            };
            WriteFile("enc.rsp", "/define:\"N\u00C4ME=1\" /nullable:enable" + Environment.NewLine + "Pr\u00F6gram.x", encoding);
            var original = new[] { "@enc.rsp" };
            var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
            AssertEx.Equal(new[] { "/define:\"N\u00C4ME=1\"", "/nullable:enable", "Pr\u00F6gram.x" }, expanded);
            AssertEquivalent(language, original, expanded);
        }

        [Theory, CombinatorialData]
        public void QuotesCommentsAndLineEndings(Language language, [CombinatorialValues("\r\n", "\n", "\r")] string newLine)
        {
            WriteFile("q.rsp", string.Join(newLine,
                "# a comment line",
                "  /define:\"A=1\"   # trailing comment",
                "\"/out:obj" + Path.DirectorySeparatorChar + "with space.dll\"",
                "/define:B\\\"C",
                "\"quoted file.x\" plain.x",
                "",
                "   ",
                "/nullable:enable"));
            var original = new[] { "@q.rsp" };
            var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
            AssertEx.Equal(new[] { "/define:\"A=1\"", "/out:obj" + Path.DirectorySeparatorChar + "with space.dll", "/define:B\\\"C", "quoted file.x", "plain.x", "/nullable:enable" }, expanded);
            AssertEquivalent(language, original, expanded);
        }

        [Theory, CombinatorialData]
        public void MalformedArgumentsAreParsedTheSameWay(Language language)
        {
            WriteFile("bad.rsp", "/nullable:maybe /define:\"unterminated" + Environment.NewLine + "/unknownoption /out:" + Environment.NewLine + "/define:OK");
            var original = new[] { "@bad.rsp", "Program.x" };
            var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
            AssertEquivalent(language, original, expanded);
            Assert.NotEmpty(Parse(language, expanded, _projectDirectory).Errors);
        }

        // ---- /noconfig ----------------------------------------------------------------------------------------------------

        [Theory, CombinatorialData]
        public void TopLevelNoConfigIsKept(Language language)
        {
            WriteFile("nullable.rsp", "/nullable:enable");
            var task = CreateTask(language, nullable: null, "nullable.rsp");
            task.NoConfig = true;
            var (expanded, _) = Run(task, expand: true);
            Assert.Equal("/noconfig", expanded.First());
            Assert.Equal("/nullable:enable", expanded.Last());
        }

        [Theory, CombinatorialData]
        public void ResponseFileNoConfigIsNotPromoted(Language language, [CombinatorialValues("/noconfig", "-NOCONFIG")] string noConfig)
        {
            WriteFile("nc.rsp", noConfig + " /nullable:enable" + Environment.NewLine + "@nested-nc.rsp");
            WriteFile("nested-nc.rsp", "/define:N " + noConfig);
            var (original, _) = Run(CreateTask(language, nullable: null, "nc.rsp"), expand: false);
            var (expanded, _) = Run(CreateTask(language, nullable: null, "nc.rsp"), expand: true);
            Assert.DoesNotContain(expanded, a => a.Equals("/noconfig", StringComparison.OrdinalIgnoreCase) || a.Equals("-noconfig", StringComparison.OrdinalIgnoreCase));
            AssertEquivalent(language, original, expanded, expectNoConfigWarning: true);
        }

        // ---- Position relative to non-option arguments ----------------------------------------------------------------

        [Theory, CombinatorialData]
        public void ResponseFilesBeforeBetweenAndAfterNonOptions(Language language)
        {
            WriteFile("src.rsp", "b.x /define:FROM_RSP" + Environment.NewLine + "c.x");
            foreach (var original in new[]
            {
                new[] { "@src.rsp", "a.x", "d.x" },
                new[] { "a.x", "@src.rsp", "d.x" },
                new[] { "a.x", "d.x", "@src.rsp" },
                new[] { "-", "@src.rsp", "a.x" },
                new[] { "--", "@src.rsp", "a.x" },
            })
            {
                var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
                AssertEquivalent(language, original, expanded);
            }
        }

        [Fact]
        public void DeepNestingWithinTheStackIsExpanded()
        {
            const int depth = 200;
            for (var i = 0; i < depth; i++)
            {
                WriteFile($"n{i}.rsp", $"/define:D{i} @n{i + 1}.rsp");
            }

            WriteFile($"n{depth}.rsp", "/define:END");
            var messages = new List<string>();
            var expanded = CreateExpander(messages).Expand(new List<string> { "@n0.rsp" });
            Assert.Empty(messages);
            Assert.Equal(depth + 1, expanded.Count);
            Assert.Equal("/define:END", expanded.Last());
        }

        // ---- Response file directories (IDE-3C-H3-D2-F2 review) -----------------------------------------------------------

        /// <summary>
        /// For VB the compiler adds the directory of every response file it reads (top-level and nested) to ReferencePaths,
        /// and resolves /reference, /link, /addmodule and /analyzer names through them; csc does not. Expansion keeps
        /// every option, reference and analyzer argument, so the only difference is that search path.
        /// </summary>
        [Theory, CombinatorialData]
        public void ResponseFileDirectoriesOnlyChangeTheReferenceSearchPath(Language language)
        {
            var shared = Temp.CreateDirectory().Path;
            File.WriteAllText(Path.Combine(shared, "shared.rsp"), "/define:FROM_SHARED /reference:SharedLib.dll /link:SharedInterop.dll /addmodule:SharedModule.netmodule /analyzer:SharedAnalyzer.dll @" + Path.Combine("nested", "nested.rsp"));
            foreach (var name in new[] { "SharedLib.dll", "SharedInterop.dll", "SharedModule.netmodule", "SharedAnalyzer.dll" })
            {
                File.WriteAllText(Path.Combine(shared, name), "not metadata");
            }

            WriteFile("local.rsp", "/define:FROM_LOCAL /link:LocalInterop.dll");
            WriteFile("LocalInterop.dll", "not metadata");
            WriteFile(Path.Combine("nested", "nested.rsp"), "/define:FROM_NESTED /addmodule:NestedModule.netmodule");
            WriteFile(Path.Combine("nested", "NestedModule.netmodule"), "not metadata");
            var responseFiles = new[] { "local.rsp", Path.Combine(shared, "shared.rsp") };

            var (original, _) = Run(CreateTask(language, nullable: null, responseFiles), expand: false);
            var (expanded, _) = Run(CreateTask(language, nullable: null, responseFiles), expand: true);
            AssertEquivalent(language, original, expanded);

            var before = Parse(language, original, _projectDirectory);
            var after = Parse(language, expanded, _projectDirectory);
            var responseFileDirectories = new[] { _projectDirectory, shared, Path.Combine(_projectDirectory, "nested") };
            if (language == Language.VisualBasic)
            {
                Assert.All(responseFileDirectories, d => Assert.Contains(before.ReferencePaths, p => SameDirectory(p, d)));
            }
            else
            {
                AssertEx.Equal(before.ReferencePaths, after.ReferencePaths);
            }

            Assert.All(responseFileDirectories, d => Assert.DoesNotContain(after.ReferencePaths, p => SameDirectory(p, d)));

            // Search order of FileUtilities.ResolveRelativePath for a simple file name: the base directory, then ReferencePaths.
            var names = new[] { "LocalInterop.dll", "SharedLib.dll", "SharedInterop.dll", "SharedModule.netmodule", "SharedAnalyzer.dll", "NestedModule.netmodule" };
            var resolvedBefore = names.Where(n => Resolves(before, n)).ToArray();
            var resolvedAfter = names.Where(n => Resolves(after, n)).ToArray();
            AssertEx.Equal(language == Language.VisualBasic ? names : new[] { "LocalInterop.dll" }, resolvedBefore);
            AssertEx.Equal(new[] { "LocalInterop.dll" }, resolvedAfter);

            static bool SameDirectory(string a, string b) =>
                string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

            static bool Resolves(CommandLineArguments arguments, string name) =>
                new[] { arguments.BaseDirectory! }.Concat(arguments.ReferencePaths).Any(d => File.Exists(Path.Combine(d, name)));
        }

        /// <summary>
        /// Cyclic, missing, unreadable and malformed response files, and a fan-out the compiler would also flatten, in one
        /// design-time run: the task succeeds without running a compiler (the tool path does not exist), reports no error
        /// or warning, keeps the arguments it cannot expand, and expands the rest exactly as the compiler would.
        /// </summary>
        [Theory, CombinatorialData]
        public void PathologicalResponseFilesNeverRunTheCompilerOrFailTheTask(Language language)
        {
            const int depth = 10;
            WriteFile("self.rsp", "/define:SELF @self.rsp");
            Directory.CreateDirectory(Path.Combine(_projectDirectory, "dir.rsp"));
            WriteFile("bad.rsp", "/nullable:maybe /define:\"unterminated" + Environment.NewLine + "/out:");
            for (var i = 0; i < depth; i++)
            {
                WriteFile($"fan{i}.rsp", $"@fan{i + 1}.rsp @fan{i + 1}.rsp");
            }

            WriteFile($"fan{depth}.rsp", "/define:LEAF");

            var task = CreateTask(language, nullable: null, "self.rsp", "missing.rsp", "dir.rsp", "bad.rsp", "fan0.rsp");
            var engine = new MockEngine();
            task.BuildEngine = engine;
            task.TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(_projectDirectory);
            task.ProvideCommandLineArgs = true;
            task.SkipCompilerExecution = true;
            task.ExpandResponseFilesInCommandLineArgs = true;
            var exitCode = task.ExecuteTool(Path.Combine(_projectDirectory, "no-such-tool", "tool.exe"), task.GenerateResponseFileContents(), "", new TestableCompilerServerLogger());

            Assert.Equal(0, exitCode);
            Assert.DoesNotContain("ERROR", engine.Log);
            Assert.DoesNotContain("WARNING", engine.Log);
            Assert.False(File.Exists(Path.Combine(_projectDirectory, "obj", "P.dll")));
            var arguments = task.CommandLineArgs!.Select(i => i.ItemSpec).ToArray();
            Assert.Contains("@self.rsp", arguments);
            Assert.Contains("@missing.rsp", arguments);
            Assert.Contains("@dir.rsp", arguments);
            Assert.DoesNotContain("@bad.rsp", arguments);
            Assert.DoesNotContain("@fan0.rsp", arguments);
            Assert.Equal(1 << depth, arguments.Count(a => a == "/define:LEAF"));

            // The compiler's own flattening of the expandable files gives the same result (it cannot parse the cycle).
            var original = new[] { "@bad.rsp", "@fan0.rsp", "Program.x" };
            var expanded = CreateExpander(new List<string>()).Expand(original.ToList()).ToArray();
            AssertEquivalent(language, original, expanded);
        }

        [Theory]
        [InlineData(null, null, "")]
        [InlineData("VbNextStable", null, "true")]
        [InlineData("VbNextStable", "false", "false")]
        [InlineData(null, "true", "true")]
        public void TargetsOptInOnlyWithTheIsolatedIntegration(string? roslynHive, string? explicitValue, string expected)
        {
            var globalProperties = new Dictionary<string, string>();
            if (roslynHive is not null)
            {
                globalProperties["RoslynHive"] = roslynHive;
            }

            if (explicitValue is not null)
            {
                globalProperties["ExpandResponseFilesInDesignTimeCommandLineArgs"] = explicitValue;
            }

            using var collection = new Microsoft.Build.Evaluation.ProjectCollection();
            var project = new Microsoft.Build.Evaluation.Project(
                System.Xml.XmlReader.Create(new StringReader("<Project><Import Project=\"Microsoft.Managed.Core.targets\" /></Project>")),
                globalProperties,
                toolsVersion: null,
                collection);
            Assert.Equal(expected, project.GetPropertyValue("ExpandResponseFilesInDesignTimeCommandLineArgs"));
        }

        [Theory]
        [InlineData("Microsoft.CSharp.Core.targets")]
        [InlineData("Microsoft.VisualBasic.Core.targets")]
        public void CompilerTargetsPassTheDesignTimeProperty(string targetsFile)
        {
            var targets = File.ReadAllText(Path.Combine(Path.GetDirectoryName(typeof(DesignTimeResponseFileExpansionTests).Assembly.Location)!, targetsFile));
            Assert.Contains("ExpandResponseFilesInCommandLineArgs=\"$(ExpandResponseFilesInDesignTimeCommandLineArgs)\"", targets);
        }
    }
}
