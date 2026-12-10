// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.ProjectSystem;
using Microsoft.VisualStudio.Threading;

namespace Roslyn.Compilers.Extension
{
    /// <summary>
    /// The global properties both CPS providers return: <c>RoslynHive</c> with the resolved hive, or nothing when the
    /// hive cannot be determined. Kept separate from the CPS base class so the behaviour has one implementation.
    /// </summary>
    internal sealed class RoslynHiveGlobalProperties
    {
        private readonly RoslynHiveResolver _resolver;
        private readonly Func<JoinableTaskFactory> _getJoinableTaskFactory;
        private readonly Func<CancellationToken, Task<string?>> _readLocalRegistryRootAsync;

        internal RoslynHiveGlobalProperties(
            RoslynHiveResolver resolver,
            Func<JoinableTaskFactory> getJoinableTaskFactory,
            Func<CancellationToken, Task<string?>> readLocalRegistryRootAsync)
        {
            _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
            _getJoinableTaskFactory = getJoinableTaskFactory ?? throw new ArgumentNullException(nameof(getJoinableTaskFactory));
            _readLocalRegistryRootAsync = readLocalRegistryRootAsync ?? throw new ArgumentNullException(nameof(readLocalRegistryRootAsync));
        }

        internal async Task<IImmutableDictionary<string, string>> GetAsync(CancellationToken cancellationToken)
        {
            string? hive;
            try
            {
                hive = await _resolver.GetHiveAsync(_getJoinableTaskFactory(), _readLocalRegistryRootAsync, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Fail safe: build exactly as a host without this extension would.
                return Empty.PropertiesMap;
            }

            return hive is null
                ? Empty.PropertiesMap
                : Empty.PropertiesMap.Add(RoslynHiveResolver.PropertyName, hive);
        }
    }
}
