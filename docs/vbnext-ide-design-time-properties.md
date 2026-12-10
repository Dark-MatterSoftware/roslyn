# VB.Next IDE: RoslynHive in CPS design-time and real builds

Status: implemented in IDE-3C-H3-D2-F1; design-time response-file expansion added in IDE-3C-H3-D2-F2. The owner formally accepted H3 (IDE-3C-H3-D2-F2 retry 3) on December 10, 2026 (t496u), after 12 owner-run live verification sessions on the Stable host. The acceptance record, with its evidence classifications and qualifications, is the IDE-3C H3 current-status section of [vbnext-agent-handoff.md](vbnext-agent-handoff.md). IDE-3C remains open.

## Problem

The VB.Next compiler extension (`src/Compilers/Extension`) points MSBuild at its own compiler, tasks and targets through per-user ImportBefore files. Those files take effect only when the `RoslynHive` global property names the experimental hive (for example `VisualStudio.18.0_<instance id><root suffix>`).

Before this change the extension exported one CPS global-properties provider, `SetGlobalGlobalPropertiesForCPS`, with `designTimeBuildProperties: false`. It returned the static `CompilerPackage.RoslynHive`, which is set only during the package's background load. So:

- CPS design-time builds never received `RoslynHive`. They used the stock VB core targets, which do not pass `<Nullable>` to the compiler. The language service then got a design-time command line without `/nullable:` (IDE-3C-H3-D2).
- A real build that started before the package finished loading also got no `RoslynHive`.

## Design

| Type | Role |
| --- | --- |
| `SetGlobalGlobalPropertiesForCPS` | Real builds. Type name, export (`designTimeBuildProperties: false`) and `AppliesTo` are unchanged. |
| `SetDesignTimeGlobalPropertiesForCPS` (new) | Design-time builds: the same provider exported with `designTimeBuildProperties: true` and the same `AppliesTo`. |
| `RoslynHiveGlobalPropertiesProviderBase` (new) | Shared CPS base class (`StaticGlobalPropertiesProviderBase`). |
| `RoslynHiveGlobalProperties` (new) | The one implementation both exports use: `{RoslynHive=<hive>}`, or no properties when the hive cannot be determined. |
| `RoslynHiveResolver` (new) | Resolves the hive once per process from `SLocalRegistry` / `ILocalRegistry2.GetLocalRegistryRoot`. |
| `CompilerPackage` | Uses the same resolver. The public static `RoslynHive` field is kept for compatibility; the providers no longer read it. |

The hive identity is the third and fourth segments of the local registry root joined by a period, which is what `CompilerPackage` has always produced. The suffix is never interpreted, so `VbNextStable`, `RoslynDev` and any other root suffix work without code changes.

Threading and failure behaviour:

- Concurrent callers share one `JoinableTask`. The switch to the main thread is asynchronous, so nothing blocks the UI thread, and a caller holding the main thread through JTF can still complete the read.
- A caller's cancellation token cancels only that caller's wait. The shared resolution continues and is not poisoned.
- A failed read, or one that finds no service or registry root, is not cached; a later request retries. A root that cannot be parsed is cached as "no hive".
- When no hive can be determined, the providers add nothing. The build then uses the stock Visual Studio compiler, as on a host without the extension.
- CPS static providers compute their value once per provider instance. If the very first request in a project fails, that project keeps the stock compiler until it is reloaded. This matches the fail-safe requirement; it is a limitation, not a retry loop.

There is no environment variable, machine-wide setting or global compiler substitution. The core compiler, nullable semantics, public APIs and language-version mappings are unchanged.

## Tests

- `src/Compilers/ExtensionTests` (`Roslyn.Compilers.Extension.UnitTests`, net472). It is not in `Roslyn.slnx`, so the deployment build graph is unchanged. Build it explicitly with `eng\build.ps1 -restore -build -solution src\Compilers\ExtensionTests\Roslyn.Compilers.Extension.UnitTests.csproj`. Coverage:
  - export metadata and importing constructors;
  - resolution before and after package initialization;
  - several hive suffixes;
  - unavailable and unparseable roots;
  - repeated and concurrent requests;
  - cancellation and main-thread use;
  - duplicate values.
  The CPS base constructor needs a running Visual Studio, so the provider tests create uninitialized provider instances and set the shared helper. The behaviour under test (`GetGlobalPropertiesAsync`) is the real code.
- `src/Workspaces/VisualBasicTest/ProjectSystem/ProjectSystemOptionsProcessorResponseFileTests.vb` drives `ProjectSystemProjectOptionsProcessor` (the path `IWorkspaceProjectContext.SetOptions` reaches) in all four nullable modes:
  - property only, response file only, both, conflicting, and none;
  - relative and spaced response-file paths;
  - evaluation-to-design-time replacement;
  - the options checksum.

## Response files

- The compiler task emits `/nullable:<Nullable>` before the response files, so a response file's `/nullable:` wins over the property. Evaluation-time and design-time arguments follow the same order.
- Response files given by `CompilerResponseFile` are resolved relative to the project directory. This is the base directory the workspace options processor uses.
- Response-file-only configuration remains supported.

Correction (IDE-3C-H3-D2-F2): an earlier version of this page said that `@file` arguments pass through the managed project system's command-line filter unchanged. That was wrong. The filter that the installed managed project system applies to design-time `CommandLineArgs` before it calls `IWorkspaceProjectContext.SetOptions` removes every argument that is not an option, and `@file` is not an option. So without the correction below, options that come only from a response file reach the workspace at evaluation time but are lost at the first design-time update.

### Design-time response-file expansion (IDE-3C-H3-D2-F2)

The defect is in the external project-system filter (see above). This repository does not change the installed Microsoft binaries. It adds a local compatibility correction in the compiler MSBuild task:

- `ManagedCompiler.ExpandResponseFilesInCommandLineArgs` (new task parameter, default `false`). When it is `true` and the task runs with both `ProvideCommandLineArgs` and `SkipCompilerExecution`, each `@file` argument in the `CommandLineArgs` output is replaced, in place, by the arguments the compiler reads from that file. Nothing else changes: the compiler command line, a build that runs the compiler, and `CommandLineArgs` of any other build keep the `@file` arguments.
- `Microsoft.Managed.Core.targets` sets `ExpandResponseFilesInDesignTimeCommandLineArgs` to `true` only when it is empty and `RoslynHive` is set, which is the case only when these targets are used through the isolated Visual Studio integration. `Microsoft.VisualBasic.Core.targets` and `Microsoft.CSharp.Core.targets` pass it to `Vbc` and `Csc`. A project can set the property to `true` or `false` explicitly. It applies to VB and C# and is not tied to `vbnext`.
- `DesignTimeResponseFileExpander` reads response files with the compiler's own code, now shared in `CommandLineUtilities`: the same line splitting, `#` comments, quote and backslash rules, `/noconfig` rule and file encoding detection. Paths resolve against the project directory, as the compiler resolves them, including nested response files.
- `CommandLineParser` calls the same shared helpers. This is a move of existing code, not a change in what the compilers accept.

Where the design-time result differs from the compiler, by design:

- `/noconfig` inside a response file is dropped, as the compiler drops it, but the design-time arguments do not carry the compiler's warning (CS2023 / BC2025). The real build still reports it. A top-level `/noconfig` is kept. This difference is an open obligation carried forward after H3.
- A response file that cannot be resolved or read, or that includes itself, stays as the original `@file` argument and the task logs a message. The project system then discards it, as before. The compiler would report an error, or, for a cycle, fail.
- For VB, the compiler adds each response file's directory to its reference search paths. The expanded arguments do not carry that. The project system delivers references separately, so workspace options are not affected. This is classification A: the owner accepted it on December 10, 2026 (t496u) as a pre-existing design-time limitation, not a regression introduced by D2-F2. It is not fixed, and the acceptance is not a general waiver of design-time and build-time parity.
- The project system still removes sources, references, analyzers, additional files and analyzer config files, including those listed inside response files, because it delivers them separately.

Tests: `src/Compilers/Core/MSBuildTaskTests/DesignTimeResponseFileExpansionTests.cs` compares the parsed result of the expanded arguments with the compiler's parse of the original arguments for both languages. `src/Workspaces/VisualBasicTest/ProjectSystem/DesignTimeResponseFileCompositionTests.vb` follows the failing sequence: task output, an emulation of the project-system filter (not the installed binary), the workspace options processor, and the resulting options and diagnostics.

Deployment: the targets and the task must come from the same deployment, because the targets pass a parameter that only the updated task has. The owner-accepted H3 deployment is the Stable host `63d3154b` with root suffix `VbNextStable`, built from `3f84d5dc532` (1,221 files, inventory digest `E39448BE…49EF`); it is experimental and machine-local.

Known separate issue F1-RSP-1 (not changed here; still open after H3 and proposed for a later, separately authorized correction): the workspace reparses options only when the argument list changes. Editing the contents of a response file, without changing the arguments, does not update the workspace options until the project's arguments change or the project reloads. With the expansion above, a design-time build that runs after such an edit now delivers changed arguments, but nothing makes a design-time build run when only a response file changes. `ProjectSystemOptionsProcessorResponseFileTests` records the current behaviour.
