// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.ProjectSystem.Build;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Moq;
using Xunit;

namespace Roslyn.Compilers.Extension.UnitTests
{
    /// <summary>
    /// Behaviour of the real-build and design-time-build RoslynHive providers and the shared resolver, through
    /// <c>GetGlobalPropertiesAsync</c> as CPS calls it.
    /// </summary>
    public sealed class RoslynHiveProviderTests : IDisposable
    {
        private const string StableRoot = @"Software\Microsoft\VisualStudio\18.0_63d3154bVbNextStable";
        private const string StableHive = "VisualStudio.18.0_63d3154bVbNextStable";
        private const string RoslynDevRoot = @"Software\Microsoft\VisualStudio\18.0_63d3154bRoslynDev";
        private const string RoslynDevHive = "VisualStudio.18.0_63d3154bRoslynDev";

        private readonly TestMainThread _mainThread = new TestMainThread();

        public void Dispose()
            => _mainThread.Dispose();

        public enum Kind
        {
            RealBuild,
            DesignTimeBuild,
        }

        private sealed class Registry
        {
            private readonly TestMainThread _mainThread;
            private int _reads;
            private int _offMainThreadReads;

            public Registry(TestMainThread mainThread, string? root, bool serviceAvailable = true, int hresult = 0)
            {
                _mainThread = mainThread;
                Root = root;
                ServiceAvailable = serviceAvailable;
                HResult = hresult;
            }

            public string? Root { get; set; }

            public bool ServiceAvailable { get; set; }

            public int HResult { get; set; }

            public int Reads => Volatile.Read(ref _reads);

            public int OffMainThreadReads => Volatile.Read(ref _offMainThreadReads);

            public IServiceProvider CreateServiceProvider()
            {
                var serviceProvider = new Mock<IServiceProvider>(MockBehavior.Strict);
                serviceProvider.Setup(s => s.GetService(typeof(SLocalRegistry))).Returns(() => ServiceAvailable ? CreateRegistry() : null!);
                return serviceProvider.Object;
            }

            private ILocalRegistry2 CreateRegistry()
            {
                var registry = new Mock<ILocalRegistry2>(MockBehavior.Strict);
                var root = Root!;
                registry.Setup(r => r.GetLocalRegistryRoot(out root)).Returns(() =>
                {
                    Interlocked.Increment(ref _reads);
                    if (!_mainThread.IsCurrent)
                    {
                        Interlocked.Increment(ref _offMainThreadReads);
                    }

                    return HResult;
                });
                return registry.Object;
            }
        }

        private Func<CancellationToken, Task<string?>> VsSource(Registry registry)
        {
            var serviceProvider = registry.CreateServiceProvider();
            return ct => RoslynHiveResolver.ReadLocalRegistryRootAsync(serviceProvider, _mainThread.Factory, ct);
        }

        private RoslynHiveGlobalPropertiesProviderBase CreateProvider(Kind kind, RoslynHiveResolver resolver, Func<CancellationToken, Task<string?>> source)
        {
            var type = kind == Kind.RealBuild ? typeof(SetGlobalGlobalPropertiesForCPS) : typeof(SetDesignTimeGlobalPropertiesForCPS);

            // The CPS base constructor (StaticGlobalPropertiesProviderBase) needs live project services that exist only
            // inside Visual Studio and cannot be mocked, so the instance is created without it. The test then supplies
            // what the importing constructor creates, with a test resolver, main thread and registry in place of the
            // shared resolver, the CPS threading policy and SLocalRegistry. GetGlobalPropertiesAsync is the real method.
            var provider = (RoslynHiveGlobalPropertiesProviderBase)FormatterServices.GetUninitializedObject(type);
            var field = typeof(RoslynHiveGlobalPropertiesProviderBase).GetField("_properties", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(provider, new RoslynHiveGlobalProperties(resolver, () => _mainThread.Factory, source));
            return provider;
        }

        private static Func<CancellationToken, Task<string?>> MustNotBeCalled
            => _ => throw new InvalidOperationException("The registry must not be read again.");

        private static async Task<T> WithTimeout<T>(Task<T> task)
        {
            var finished = await Task.WhenAny(task, Task.Delay(TestMainThread.Timeout)).ConfigureAwait(false);
            Assert.True(finished == task, "Timed out: the operation did not complete (possible deadlock).");
            return await task.ConfigureAwait(false);
        }

        private static void AssertHive(IImmutableDictionary<string, string> properties, string hive)
        {
            Assert.Equal(new[] { "RoslynHive" }, properties.Keys.ToArray());
            Assert.Equal(hive, properties["RoslynHive"]);
        }

        // A. Export metadata is covered by ExportContractTests; here both concrete providers are the CPS base type.
        [Fact]
        public void A_BothProvidersAreStaticGlobalPropertiesProviders()
        {
            var resolver = new RoslynHiveResolver();
            Assert.IsAssignableFrom<StaticGlobalPropertiesProviderBase>(CreateProvider(Kind.RealBuild, resolver, MustNotBeCalled));
            Assert.IsAssignableFrom<StaticGlobalPropertiesProviderBase>(CreateProvider(Kind.DesignTimeBuild, resolver, MustNotBeCalled));
        }

        // B. Resolution before package initialization.
        [Theory]
        [InlineData(Kind.RealBuild)]
        [InlineData(Kind.DesignTimeBuild)]
        public async Task B_ProviderResolvesTheHiveBeforePackageInitialization(Kind kind)
        {
            var registry = new Registry(_mainThread, StableRoot);
            var resolver = new RoslynHiveResolver();
            Assert.False(resolver.TryGetResolvedHive(out _));

            var properties = await WithTimeout(Task.Run(() => CreateProvider(kind, resolver, VsSource(registry)).GetGlobalPropertiesAsync(CancellationToken.None)));

            AssertHive(properties, StableHive);
            Assert.Equal(1, registry.Reads);
            Assert.Equal(0, registry.OffMainThreadReads);
            Assert.Null(CompilerPackage.RoslynHive);
        }

        // C. Behaviour after package initialization.
        [Fact]
        public async Task C_AfterPackageInitializationProvidersReuseThePackageResolution()
        {
            var registry = new Registry(_mainThread, StableRoot);
            var resolver = new RoslynHiveResolver();

            // CompilerPackage.InitializeAsync resolves through the shared resolver with its own source.
            var packageHive = await WithTimeout(Task.Run(() => resolver.GetHiveAsync(_mainThread.Factory, VsSource(registry), CancellationToken.None)));
            Assert.Equal(StableHive, packageHive);

            AssertHive(await CreateProvider(Kind.RealBuild, resolver, MustNotBeCalled).GetGlobalPropertiesAsync(CancellationToken.None), StableHive);
            AssertHive(await CreateProvider(Kind.DesignTimeBuild, resolver, MustNotBeCalled).GetGlobalPropertiesAsync(CancellationToken.None), StableHive);
            Assert.Equal(1, registry.Reads);
        }

        [Fact]
        public async Task C_PackageInitializationAfterAProviderGetsTheSameValue()
        {
            var registry = new Registry(_mainThread, StableRoot);
            var resolver = new RoslynHiveResolver();

            AssertHive(await WithTimeout(Task.Run(() => CreateProvider(Kind.DesignTimeBuild, resolver, VsSource(registry)).GetGlobalPropertiesAsync(CancellationToken.None))), StableHive);

            var packageHive = await resolver.GetHiveAsync(_mainThread.Factory, MustNotBeCalled, CancellationToken.None);
            Assert.Equal(StableHive, packageHive);
            Assert.Equal(1, registry.Reads);
        }

        // D. Multiple hive identities.
        [Theory]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154bVbNextStable", "VisualStudio.18.0_63d3154bVbNextStable")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154bRoslynDev", "VisualStudio.18.0_63d3154bRoslynDev")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_e34b10deRoslynDev", "VisualStudio.18.0_e34b10deRoslynDev")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154bVbNextP2", "VisualStudio.18.0_63d3154bVbNextP2")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154bExp", "VisualStudio.18.0_63d3154bExp")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154b", "VisualStudio.18.0_63d3154b")]
        [InlineData(@"Software\Microsoft\VSWinExpress\14.0", "VSWinExpress.14.0")]
        [InlineData(@"Software\Microsoft\VisualStudio\18.0_63d3154bVbNextStable\Configuration", "VisualStudio.18.0_63d3154bVbNextStable")]
        public void D_ParsesAnyHiveSuffixWithoutInterpretingIt(string root, string expected)
        {
            Assert.True(RoslynHiveResolver.TryParseLocalRegistryRoot(root, out var hive));
            Assert.Equal(expected, hive);
        }

        [Fact]
        public async Task D_SeparateHostsResolveTheirOwnHive()
        {
            var stable = new Registry(_mainThread, StableRoot);
            var roslynDev = new Registry(_mainThread, RoslynDevRoot);
            var stableResolver = new RoslynHiveResolver();
            var roslynDevResolver = new RoslynHiveResolver();

            var stableTask = Task.Run(() => CreateProvider(Kind.DesignTimeBuild, stableResolver, VsSource(stable)).GetGlobalPropertiesAsync(CancellationToken.None));
            var roslynDevTask = Task.Run(() => CreateProvider(Kind.DesignTimeBuild, roslynDevResolver, VsSource(roslynDev)).GetGlobalPropertiesAsync(CancellationToken.None));

            AssertHive(await WithTimeout(stableTask), StableHive);
            AssertHive(await WithTimeout(roslynDevTask), RoslynDevHive);
            AssertHive(await CreateProvider(Kind.RealBuild, stableResolver, MustNotBeCalled).GetGlobalPropertiesAsync(CancellationToken.None), StableHive);
            AssertHive(await CreateProvider(Kind.RealBuild, roslynDevResolver, MustNotBeCalled).GetGlobalPropertiesAsync(CancellationToken.None), RoslynDevHive);
        }

        // E. Normal host or unavailable identity.
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(@"Software\Microsoft\VisualStudio")]
        [InlineData(@"Software\Microsoft\VisualStudio\")]
        [InlineData(@"Software\Microsoft\\18.0")]
        public void E_RejectsRootsWithoutAHive(string? root)
        {
            Assert.False(RoslynHiveResolver.TryParseLocalRegistryRoot(root, out var hive));
            Assert.Null(hive);
        }

        [Theory]
        [InlineData(Kind.RealBuild)]
        [InlineData(Kind.DesignTimeBuild)]
        public async Task E_ServiceUnavailableAddsNothingAndRetriesLater(Kind kind)
        {
            var registry = new Registry(_mainThread, StableRoot, serviceAvailable: false);
            var resolver = new RoslynHiveResolver();
            var provider = CreateProvider(kind, resolver, VsSource(registry));

            Assert.Empty(await WithTimeout(Task.Run(() => provider.GetGlobalPropertiesAsync(CancellationToken.None))));
            Assert.False(resolver.TryGetResolvedHive(out _));

            registry.ServiceAvailable = true;
            AssertHive(await WithTimeout(Task.Run(() => provider.GetGlobalPropertiesAsync(CancellationToken.None))), StableHive);
        }

        [Fact]
        public async Task E_FailedRegistryCallAddsNothing()
        {
            var registry = new Registry(_mainThread, StableRoot, hresult: unchecked((int)0x80004005));
            var provider = CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), VsSource(registry));
            Assert.Empty(await WithTimeout(Task.Run(() => provider.GetGlobalPropertiesAsync(CancellationToken.None))));
        }

        [Fact]
        public async Task E_SourceExceptionAddsNothingAndIsNotCached()
        {
            var calls = 0;
            var resolver = new RoslynHiveResolver();
            Func<CancellationToken, Task<string?>> source = _ =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    throw new InvalidOperationException("transient");
                }

                return Task.FromResult<string?>(StableRoot);
            };

            Assert.Empty(await CreateProvider(Kind.RealBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None));
            AssertHive(await CreateProvider(Kind.RealBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None), StableHive);
            Assert.Equal(2, calls);
        }

        [Fact]
        public async Task E_UnparseableRootAddsNothingAndIsCached()
        {
            var calls = 0;
            var resolver = new RoslynHiveResolver();
            Func<CancellationToken, Task<string?>> source = _ =>
            {
                Interlocked.Increment(ref calls);
                return Task.FromResult<string?>(@"Software\Microsoft");
            };

            Assert.Empty(await CreateProvider(Kind.RealBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None));
            Assert.Empty(await CreateProvider(Kind.DesignTimeBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None));
            Assert.True(resolver.TryGetResolvedHive(out var hive));
            Assert.Null(hive);
            Assert.Equal(1, calls);
        }

        [Fact]
        public async Task E_NormalHostKeepsThePackagesHistoricalValue()
        {
            // A host without a root suffix gets what CompilerPackage always computed for it; the ImportBefore files the
            // package writes are keyed by the same value, so real and design-time builds stay consistent there too.
            var registry = new Registry(_mainThread, @"Software\Microsoft\VisualStudio\18.0_63d3154b");
            var properties = await WithTimeout(Task.Run(() => CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), VsSource(registry)).GetGlobalPropertiesAsync(CancellationToken.None)));
            AssertHive(properties, "VisualStudio.18.0_63d3154b");
        }

        // F. Repeated and concurrent requests.
        [Fact]
        public async Task F_ConcurrentRequestsShareOneResolution()
        {
            var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = 0;
            var resolver = new RoslynHiveResolver();
            Func<CancellationToken, Task<string?>> source = _ =>
            {
                Interlocked.Increment(ref calls);
                return gate.Task;
            };

            var providers = new[] { CreateProvider(Kind.RealBuild, resolver, source), CreateProvider(Kind.DesignTimeBuild, resolver, source) };
            var requests = Enumerable.Range(0, 64).Select(i => Task.Run(() => providers[i % 2].GetGlobalPropertiesAsync(CancellationToken.None))).ToArray();

            await Task.Delay(100);
            Assert.All(requests, r => Assert.False(r.IsCompleted));

            gate.SetResult(StableRoot);
            var results = await WithTimeout(Task.WhenAll(requests));

            Assert.All(results, r => AssertHive(r, StableHive));
            Assert.Equal(1, calls);

            for (var i = 0; i < 100; i++)
            {
                AssertHive(await providers[i % 2].GetGlobalPropertiesAsync(CancellationToken.None), StableHive);
            }

            Assert.Equal(1, calls);
        }

        // G. Cancellation and threading.
        [Fact]
        public async Task G_CanceledTokenIsHonoredWithoutStartingAResolution()
        {
            var calls = 0;
            var provider = CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), _ =>
            {
                Interlocked.Increment(ref calls);
                return Task.FromResult<string?>(StableRoot);
            });

            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetGlobalPropertiesAsync(cancellation.Token));
            Assert.Equal(0, calls);
        }

        [Fact]
        public async Task G_CancelingAWaitDoesNotPoisonTheResolution()
        {
            var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var calls = 0;
            var resolver = new RoslynHiveResolver();
            var provider = CreateProvider(Kind.DesignTimeBuild, resolver, _ =>
            {
                Interlocked.Increment(ref calls);
                return gate.Task;
            });

            using var cancellation = new CancellationTokenSource();
            var waiting = provider.GetGlobalPropertiesAsync(cancellation.Token);
            await Task.Delay(50);
            Assert.False(waiting.IsCompleted);

            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WithTimeout(waiting));

            gate.SetResult(StableRoot);
            AssertHive(await WithTimeout(provider.GetGlobalPropertiesAsync(CancellationToken.None)), StableHive);
            Assert.Equal(1, calls);
        }

        [Fact]
        public async Task G_RegistryIsReadOnTheMainThreadWhenCalledFromABackgroundThread()
        {
            var registry = new Registry(_mainThread, StableRoot);
            var provider = CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), VsSource(registry));
            AssertHive(await WithTimeout(Task.Run(() => provider.GetGlobalPropertiesAsync(CancellationToken.None))), StableHive);
            Assert.Equal(1, registry.Reads);
            Assert.Equal(0, registry.OffMainThreadReads);
        }

        [Fact]
        public async Task G_ProviderDoesNotBlockTheMainThread()
        {
            var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var provider = CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), _ => gate.Task);

            // Called on the main thread, the request returns at once and the main thread stays free while it waits.
            var request = await WithTimeout(_mainThread.StartOnMainThreadAsync(() => Task.FromResult(provider.GetGlobalPropertiesAsync(CancellationToken.None))));
            Assert.False(request.IsCompleted);
            Assert.Equal(42, await WithTimeout(_mainThread.StartOnMainThreadAsync(() => Task.FromResult(42))));

            gate.SetResult(StableRoot);
            AssertHive(await WithTimeout(request), StableHive);
        }

        [Fact]
        public async Task G_SynchronousMainThreadWaitDoesNotDeadlock()
        {
            // CPS may block the main thread on a joinable task that needs these properties; the registry read needs the
            // main thread too. The joinable task factory must let the read run instead of deadlocking.
            var registry = new Registry(_mainThread, StableRoot);
            var provider = CreateProvider(Kind.DesignTimeBuild, new RoslynHiveResolver(), VsSource(registry));

            var properties = await WithTimeout(_mainThread.StartOnMainThreadAsync(
                () => Task.FromResult(_mainThread.Factory.Run(() => provider.GetGlobalPropertiesAsync(CancellationToken.None)))));

            AssertHive(properties, StableHive);
            Assert.Equal(0, registry.OffMainThreadReads);
        }

        // H. No conflicting or duplicate values.
        [Fact]
        public async Task H_RealAndDesignTimeBuildsGetTheSameSingleValue()
        {
            var registry = new Registry(_mainThread, StableRoot);
            var resolver = new RoslynHiveResolver();
            var source = VsSource(registry);

            var real = await WithTimeout(Task.Run(() => CreateProvider(Kind.RealBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None)));
            var designTime = await WithTimeout(Task.Run(() => CreateProvider(Kind.DesignTimeBuild, resolver, source).GetGlobalPropertiesAsync(CancellationToken.None)));

            AssertHive(real, StableHive);
            AssertHive(designTime, StableHive);
            Assert.Equal(real.ToArray(), designTime.ToArray());
            Assert.True(resolver.TryGetResolvedHive(out var resolved));
            Assert.Equal(StableHive, resolved);
            Assert.Equal(1, registry.Reads);
        }

        [Fact]
        public void H_PropertyNameMatchesTheImportBeforeCondition()
        {
            Assert.Equal("RoslynHive", RoslynHiveResolver.PropertyName);
        }
    }
}
