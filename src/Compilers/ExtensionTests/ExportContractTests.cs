// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.ProjectSystem;
using Microsoft.VisualStudio.ProjectSystem.Build;
using Microsoft.VisualStudio.Shell;
using Xunit;

namespace Roslyn.Compilers.Extension.UnitTests
{
    /// <summary>
    /// Contract tests over what MEF and CPS see: the exported types, their export metadata and their importing
    /// constructors. They compile against the extension with or without a design-time export.
    /// </summary>
    public sealed class ExportContractTests
    {
        private static readonly Assembly s_extensionAssembly = typeof(CompilerPackage).Assembly;

        private static List<(Type Type, bool DesignTime)> GetGlobalPropertiesExports()
        {
            var result = new List<(Type, bool)>();
            foreach (var type in s_extensionAssembly.GetTypes())
            {
                foreach (var data in type.GetCustomAttributesData())
                {
                    if (data.AttributeType == typeof(ExportBuildGlobalPropertiesProviderAttribute))
                    {
                        var designTime = data.ConstructorArguments.Count == 1 && (bool)data.ConstructorArguments[0].Value!;
                        result.Add((type, designTime));
                    }
                }
            }

            return result;
        }

        private static string GetAppliesTo(Type type)
            => type.GetCustomAttributes<AppliesToAttribute>().Single().AppliesTo;

        [Fact]
        public void A_ExportsOneRealBuildAndOneDesignTimeBuildProvider()
        {
            var exports = GetGlobalPropertiesExports();

            Assert.Single(exports, e => !e.DesignTime);
            Assert.Single(exports, e => e.DesignTime);
            Assert.Equal(2, exports.Count);
            Assert.Equal(2, exports.Select(e => e.Type).Distinct().Count());

            foreach (var export in exports)
            {
                Assert.True(typeof(StaticGlobalPropertiesProviderBase).IsAssignableFrom(export.Type), export.Type.FullName);
                Assert.Equal("(CSharp | VB) & LanguageService", GetAppliesTo(export.Type));
                Assert.Single(export.Type.GetConstructors(), c => c.GetCustomAttribute<ImportingConstructorAttribute>() != null);
            }
        }

        [Fact]
        public void A_RealBuildExportKeepsItsTypeName()
        {
            var real = GetGlobalPropertiesExports().Single(e => !e.DesignTime);
            Assert.Equal("Roslyn.Compilers.Extension.SetGlobalGlobalPropertiesForCPS", real.Type.FullName);
        }

        [Fact]
        public void A_ImportingConstructorsDoNotDependOnCompilerPackage()
        {
            // Each export imports the CPS project service and the shell service provider (for SLocalRegistry), so it
            // can resolve the hive itself instead of reading state that CompilerPackage sets during background load.
            foreach (var export in GetGlobalPropertiesExports())
            {
                var constructor = export.Type.GetConstructors().Single(c => c.GetCustomAttribute<ImportingConstructorAttribute>() != null);
                var parameters = constructor.GetParameters();
                Assert.Equal(new[] { typeof(IProjectService), typeof(IServiceProvider) }, parameters.Select(p => p.ParameterType).ToArray());
                Assert.Equal(typeof(SVsServiceProvider), parameters[1].GetCustomAttribute<ImportAttribute>()?.ContractType);
            }
        }
    }
}
