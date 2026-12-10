// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.ComponentModel.Composition;
using Microsoft.VisualStudio.ProjectSystem;
using Microsoft.VisualStudio.ProjectSystem.Build;
using Microsoft.VisualStudio.Shell;

namespace Roslyn.Compilers.Extension
{
    /// <summary>
    /// RoslynHive for CPS design-time builds, so the command line the language service receives (CompileDesignTime)
    /// comes from the same compiler targets as a real build.
    /// </summary>
    [ExportBuildGlobalPropertiesProvider(designTimeBuildProperties: true)]
    [AppliesTo("(" + ProjectCapabilities.CSharp + " | " + ProjectCapabilities.VB + ")" + " & " + ProjectCapabilities.LanguageService)]
    public class SetDesignTimeGlobalPropertiesForCPS : RoslynHiveGlobalPropertiesProviderBase
    {
        [ImportingConstructor]
        [Obsolete("This exported object must be obtained through the MEF export provider.", error: true)]
        public SetDesignTimeGlobalPropertiesForCPS(IProjectService projectService, [Import(typeof(SVsServiceProvider))] IServiceProvider serviceProvider)
            : base(projectService, serviceProvider)
        {
        }
    }
}
