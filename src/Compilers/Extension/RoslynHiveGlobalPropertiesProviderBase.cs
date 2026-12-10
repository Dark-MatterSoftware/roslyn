// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.ProjectSystem;
using Microsoft.VisualStudio.ProjectSystem.Build;

namespace Roslyn.Compilers.Extension
{
    /// <summary>
    /// Supplies the RoslynHive global property to CPS builds so the ImportBefore files written by
    /// <see cref="CompilerPackage"/> select this extension's compiler, tasks and targets. The value comes from
    /// <see cref="RoslynHiveResolver.Shared"/>, not from state the package sets during its background load, so it is
    /// present for the first real or design-time build even when that runs before the package initializes. When the
    /// hive cannot be determined the provider adds nothing and the build uses the stock Visual Studio compiler.
    /// </summary>
    public abstract class RoslynHiveGlobalPropertiesProviderBase : StaticGlobalPropertiesProviderBase
    {
        private readonly RoslynHiveGlobalProperties _properties;

        private protected RoslynHiveGlobalPropertiesProviderBase(IProjectService projectService, IServiceProvider serviceProvider)
            : base(projectService.Services)
        {
            _properties = new RoslynHiveGlobalProperties(
                RoslynHiveResolver.Shared,
                () => projectService.Services.ThreadingPolicy.JoinableTaskFactory,
                cancellationToken => RoslynHiveResolver.ReadLocalRegistryRootAsync(serviceProvider, projectService.Services.ThreadingPolicy.JoinableTaskFactory, cancellationToken));
        }

        public sealed override Task<IImmutableDictionary<string, string>> GetGlobalPropertiesAsync(CancellationToken cancellationToken)
            => _properties.GetAsync(cancellationToken);
    }
}
