// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;

namespace Roslyn.Compilers.Extension
{
    /// <summary>
    /// Resolves the RoslynHive identity (for example "VisualStudio.18.0_63d3154bVbNextStable") from the Visual Studio
    /// local registry root, once per process, and shares the result between <see cref="CompilerPackage"/> and the CPS
    /// global properties providers. Whichever asks first does the work; real builds, design-time builds and the
    /// package then see the same value regardless of the order in which they start.
    /// </summary>
    internal sealed class RoslynHiveResolver
    {
        internal const string PropertyName = "RoslynHive";

        /// <summary>
        /// The process-wide resolver used by the package and the exported providers.
        /// </summary>
        internal static RoslynHiveResolver Shared { get; } = new RoslynHiveResolver();

        private readonly object _gate = new object();
        private JoinableTask<string?>? _resolution;
        private string? _hive;
        private int _resolved;

        /// <summary>
        /// Parses a local registry root such as <c>Software\Microsoft\VisualStudio\18.0_63d3154bVbNextStable</c> into
        /// <c>VisualStudio.18.0_63d3154bVbNextStable</c>: the third and fourth segments joined by a period, as
        /// CompilerPackage has always done. The hive suffix is never interpreted, so any root suffix works.
        /// </summary>
        internal static bool TryParseLocalRegistryRoot(string? localRegistryRoot, out string? hive)
        {
            hive = null;
            if (string.IsNullOrEmpty(localRegistryRoot))
            {
                return false;
            }

            var parts = localRegistryRoot!.Split('\\');
            if (parts.Length < 4 || parts[2].Length == 0 || parts[3].Length == 0)
            {
                return false;
            }

            hive = parts[2] + "." + parts[3];
            return true;
        }

        /// <summary>
        /// Reads the local registry root through SLocalRegistry. Switches to the main thread asynchronously; never blocks.
        /// Returns null when the service is not available.
        /// </summary>
        internal static async Task<string?> ReadLocalRegistryRootAsync(IServiceProvider serviceProvider, JoinableTaskFactory joinableTaskFactory, CancellationToken cancellationToken)
        {
            await joinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            if (serviceProvider.GetService(typeof(SLocalRegistry)) is not ILocalRegistry2 localRegistry)
            {
                return null;
            }

            return ErrorHandler.Succeeded(localRegistry.GetLocalRegistryRoot(out var localRegistryRoot))
                ? localRegistryRoot
                : null;
        }

        /// <summary>
        /// True once a resolution has completed; <paramref name="hive"/> is then the resolved value, or null when the
        /// registry root could not be parsed.
        /// </summary>
        internal bool TryGetResolvedHive(out string? hive)
        {
            if (Volatile.Read(ref _resolved) == 1)
            {
                hive = _hive;
                return true;
            }

            hive = null;
            return false;
        }

        /// <summary>
        /// Returns the hive, resolving it on first use with <paramref name="readLocalRegistryRootAsync"/>. Concurrent
        /// callers share one resolution. <paramref name="cancellationToken"/> cancels only this caller's wait: the
        /// shared resolution keeps running and is not poisoned. A resolution that fails or finds no registry root is not
        /// cached, so a later call tries again.
        /// </summary>
        internal async Task<string?> GetHiveAsync(
            JoinableTaskFactory joinableTaskFactory,
            Func<CancellationToken, Task<string?>> readLocalRegistryRootAsync,
            CancellationToken cancellationToken)
        {
            if (joinableTaskFactory is null)
            {
                throw new ArgumentNullException(nameof(joinableTaskFactory));
            }

            if (readLocalRegistryRootAsync is null)
            {
                throw new ArgumentNullException(nameof(readLocalRegistryRootAsync));
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (TryGetResolvedHive(out var resolved))
            {
                return resolved;
            }

            JoinableTask<string?> resolution;
            lock (_gate)
            {
                if (_resolution is null || (_resolution.IsCompleted && Volatile.Read(ref _resolved) == 0))
                {
                    _resolution = joinableTaskFactory.RunAsync(() => ResolveAsync(readLocalRegistryRootAsync));
                }

                resolution = _resolution;
            }

            return await resolution.JoinAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task<string?> ResolveAsync(Func<CancellationToken, Task<string?>> readLocalRegistryRootAsync)
        {
            // Leave the caller's stack (and _gate) before touching any service.
            await TaskScheduler.Default.SwitchTo(alwaysYield: true);

            // The shared resolution is not tied to any one caller's cancellation token.
            var localRegistryRoot = await readLocalRegistryRootAsync(CancellationToken.None).ConfigureAwait(false);
            if (localRegistryRoot is null)
            {
                return null;
            }

            TryParseLocalRegistryRoot(localRegistryRoot, out var hive);
            _hive = hive;
            Volatile.Write(ref _resolved, 1);
            return hive;
        }
    }
}
