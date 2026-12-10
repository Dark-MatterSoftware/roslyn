# VB.Next IDE: RoslynHive in CPS design-time and real builds

Status: implemented in IDE-3C-H3-D2-F1. Owner live verification (H3) is pending. This page does not record acceptance.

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
- `@file` arguments pass through the managed project system's command-line filter unchanged.
- Response-file-only configuration remains supported.

Known separate issue (not changed here; proposed for a later, separately authorized correction): the workspace reparses options only when the argument list changes. Editing the contents of a response file, without changing the arguments, does not update the workspace options until the project's arguments change or the project reloads. `ProjectSystemOptionsProcessorResponseFileTests` records the current behaviour.
