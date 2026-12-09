// Vb.Next host compatibility scan (static, metadata only; nothing is loaded or executed).
//
// Forward scan: host assemblies under <host IDE> that reference an assembly the deployment redirects (deployment
// .pkgdef bindingRedirection) are checked against the deployed assemblies: every referenced type (following type
// forwarders) and every referenced member by full signature, and every referenced version against the redirect range.
// Reverse scan: deployed 42.42.42.42 assemblies that reference non-deployment assemblies are checked against the
// host (lenient union of all host copies plus assemblies shipped in the deployment): types, members by full
// signature, and binding evidence for the referenced version (devenv.exe.config, in-box .pkgdef files, deployment
// .pkgdef files, codeBase entries, or an exact-version copy).
// MEF: Export-style attributes on deployed types and members are decoded where possible, and every System.Type
// argument (contract type) is resolved by full name in the deployment or host.
//
// Classification: Blocking; BoundedKnownLimitation:Razor (Razor consumers or Razor types; reported, never hidden);
// OutsideScanRoot (a missing assembly that exists elsewhere under the installation root); Advisory (binding that
// static inspection cannot prove, for example a higher-version copy with no redirect found).
// Static inspection does not show runtime MEF composition, ServiceHub process compatibility, AppDomain resolve
// handlers, or load-context behavior.
//
// Binding model. Visual Studio merges .pkgdef binding entries into a per-hive devenv.exe.config when the hive is
// configured (first launch). Pass that merged file as the optional fifth argument to evaluate the actual bindings;
// shared-dependency retargets are then Blocking when a member is missing. Without it the merge outcome is unknown:
// references the deployment range could retarget are checked against the retarget copy and reported as
// Advisory:BindingMergeUnknown, to be re-checked with the merged file after the first launch.
//
// Usage: HostCompatScan <installation root> <deployment Extensions\Microsoft> <out text> <out json> [merged devenv.exe.config]
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

static class HostCompatScan
{
    const string ToolVersion = "1";
    const string DeployedVersion = "42.42.42.42";

    sealed class TypeInfo
    {
        public string Assembly; public string BaseType;
        public HashSet<string> Members = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> Shapes = new HashSet<string>(StringComparer.Ordinal);
    }
    sealed class AsmInfo
    {
        public string Name, Version, Path;
        public Dictionary<string, TypeInfo> Types = new Dictionary<string, TypeInfo>(StringComparer.Ordinal);
        public Dictionary<string, string> Forwarded = new Dictionary<string, string>(StringComparer.Ordinal);
    }
    sealed class Redirect { public string Source, Name, OldVersion, NewVersion, CodeBase, Kind; }
    sealed class Finding { public string Direction, Kind, Classification, Consumer, ConsumerPath, Target, Detail; }

    static readonly string[] Framework = { "mscorlib", "netstandard", "System", "Microsoft.CSharp", "Microsoft.VisualBasic", "WindowsBase", "PresentationCore", "PresentationFramework", "Accessibility", "UIAutomationProvider", "UIAutomationTypes", "WindowsFormsIntegration", "System.Runtime", "Microsoft.Win32.Primitives" };

    static readonly List<Finding> Findings = new List<Finding>();
    static readonly SortedDictionary<string, SortedSet<string>> SharedRetargets = new SortedDictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
    static bool IsFramework(string name) { return Framework.Contains(name) || name.StartsWith("System.", StringComparison.Ordinal) || name == "System.Numerics"; }
    static readonly Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);
    static void Count(string key, int by = 1) { int v; Counts.TryGetValue(key, out v); Counts[key] = v + by; }

    static int Main(string[] args)
    {
        if (args.Length != 4 && args.Length != 5) { Console.Error.WriteLine("Usage: HostCompatScan <installation root> <deployment Extensions\\Microsoft> <out text> <out json> [merged devenv.exe.config]"); return 2; }
        string mergedPath = args.Length == 5 ? Path.GetFullPath(args[4]) : null;
        if (mergedPath != null && !File.Exists(mergedPath)) throw new FileNotFoundException(mergedPath);
        string installRoot = Path.GetFullPath(args[0]).TrimEnd('\\'), deployRoot = Path.GetFullPath(args[1]).TrimEnd('\\');
        string outText = args[2], outJson = args[3];
        string hostIde = Path.Combine(installRoot, "Common7", "IDE");
        string hostConfig = Path.Combine(hostIde, "devenv.exe.config");
        foreach (var p in new[] { hostIde, deployRoot }) if (!Directory.Exists(p)) throw new DirectoryNotFoundException(p);
        if (!File.Exists(hostConfig)) throw new FileNotFoundException(hostConfig);
        if (File.Exists(outText) || File.Exists(outJson)) throw new IOException("Output exists; refusing to overwrite.");
        string started = DateTime.Now.ToString("o");

        // Deployment pkgdef redirects and codeBase entries.
        var deployRedirects = new List<Redirect>();
        foreach (var f in Directory.EnumerateFiles(deployRoot, "*.pkgdef", SearchOption.AllDirectories)) deployRedirects.AddRange(ParsePkgdef(f, deployRoot, "deployment"));
        var deployRedirectNames = new HashSet<string>(deployRedirects.Where(r => r.Kind == "bindingRedirect").Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        Count("deployment.pkgdefRedirects", deployRedirects.Count(r => r.Kind == "bindingRedirect"));
        Count("deployment.pkgdefCodeBases", deployRedirects.Count(r => r.Kind == "codeBase"));

        // Deployment assemblies.
        var deployed42 = new Dictionary<string, AsmInfo>(StringComparer.OrdinalIgnoreCase);
        var deployedOther = new Dictionary<string, List<AsmInfo>>(StringComparer.OrdinalIgnoreCase);
        var deployedFiles42 = new List<string>();
        foreach (var f in Directory.EnumerateFiles(deployRoot, "*.dll", SearchOption.AllDirectories))
        {
            if (f.IndexOf("SemanticSearchRefs", StringComparison.OrdinalIgnoreCase) >= 0) { Count("deployment.skippedSemanticSearchRefs"); continue; }
            if (f.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase)) continue;
            var a = Index(f, deployRoot); if (a == null) continue;
            if (a.Version == DeployedVersion) { deployedFiles42.Add(f); if (!deployed42.ContainsKey(a.Name)) deployed42[a.Name] = a; }
            else Add(deployedOther, a);
        }
        Count("deployment.assemblies42", deployed42.Count);
        Count("deployment.otherAssemblyNames", deployedOther.Count);

        // Redirect codeBase targets must exist with the redirected version.
        foreach (var r in deployRedirects.Where(x => x.CodeBase != null))
        {
            var path = r.CodeBase;
            if (!File.Exists(path)) { Add("deployment", "REDIRECT-CODEBASE-MISSING", r.Source, r.Source, r.Name, r.CodeBase); continue; }
            var a = Index(path, deployRoot); string want = r.Kind == "bindingRedirect" ? r.NewVersion : r.OldVersion;
            if (a == null || a.Version != want) Add("deployment", "REDIRECT-CODEBASE-VERSION", r.Source, r.Source, r.Name, "codeBase " + r.CodeBase + " has version " + (a == null ? "none" : a.Version) + ", entry names " + want);
            else Count("deployment.codeBasesVerified");
        }
        foreach (var n in deployRedirectNames) if (!deployed42.ContainsKey(n) && !deployedOther.ContainsKey(n)) Add("deployment", "REDIRECT-WITHOUT-ASSEMBLY", "pkgdef", deployRoot, n, "redirected name has no assembly in the deployment");

        // Host binding evidence.
        var hostRedirects = ParseConfig(hostConfig);
        var inboxRedirects = new List<Redirect>();
        foreach (var f in Directory.EnumerateFiles(hostIde, "*.pkgdef", SearchOption.AllDirectories)) inboxRedirects.AddRange(ParsePkgdef(f, hostIde, "inbox"));
        var merged = mergedPath != null ? ParseConfig(mergedPath) : null;
        if (merged != null) Count("merged.entries", merged.Count);
        MergedConfig = merged;
        Count("host.configRedirects", hostRedirects.Count);
        Count("host.inboxPkgdefRedirects", inboxRedirects.Count);

        // Host assemblies: Common7\IDE (consumers and providers) and <root>\SharedAssemblies (providers, bound by codeBase).
        var hostAll = new Dictionary<string, List<AsmInfo>>(StringComparer.OrdinalIgnoreCase);
        var hostFiles = new List<Tuple<string, string>>();
        string shared = Path.Combine(installRoot, "SharedAssemblies");
        foreach (var root in new[] { hostIde, shared })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.EnumerateFiles(root, "*.dll", SearchOption.AllDirectories))
            {
                if (f.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase)) continue;
                AsmInfo a;
                try { a = Index(f, root); } catch (Exception ex) { Count("host.readErrors"); Add("host", "HOST-READ-ERROR", Path.GetFileName(f), f, "", ex.GetType().Name + ": " + ex.Message); continue; }
                if (a == null) continue;
                if (root == hostIde) hostFiles.Add(Tuple.Create(f, a.Name)); else Count("host.sharedAssemblies");
                Add(hostAll, a);
            }
        }
        // Names the deployment provides: every name it redirects to 42.42.42.42, and every other redirected name the
        // host neither binds nor ships. The remaining deployment redirects are shared dependencies (see below).
        var hostBound = new HashSet<string>(hostRedirects.Concat(inboxRedirects).Where(r => r.Kind == "bindingRedirect").Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        var redirectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sharedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in deployRedirects.Where(x => x.Kind == "bindingRedirect"))
        {
            bool provided;
            if (merged != null)
            {
                // With the merged file, the deployment provides a name exactly when the merged binding points into it.
                provided = merged.Any(m => m.Name.Equals(r.Name, StringComparison.OrdinalIgnoreCase) && (m.NewVersion == DeployedVersion || (m.CodeBase != null && m.CodeBase.StartsWith(deployRoot + "\\", StringComparison.OrdinalIgnoreCase))));
            }
            else provided = r.NewVersion == DeployedVersion || (!hostBound.Contains(r.Name) && !hostAll.ContainsKey(r.Name));
            if (provided) redirectedNames.Add(r.Name); else sharedNames.Add(r.Name);
        }
        sharedNames.ExceptWith(redirectedNames);
        Count("deployment.providedNames", redirectedNames.Count);
        Count("deployment.sharedDependencyNames", sharedNames.Count);
        var host = new Dictionary<string, List<AsmInfo>>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in hostAll)
        {
            if (redirectedNames.Contains(kv.Key)) { Count("host.copiesReplacedByDeployment", kv.Value.Count); continue; }
            host[kv.Key] = kv.Value;
        }
        Count("host.assemblyNames", host.Count);
        // Names elsewhere under the installation root (outside Common7\IDE), for OutsideScanRoot classification.
        var outside = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.EnumerateFiles(installRoot, "*.dll", SearchOption.AllDirectories))
        {
            if (f.StartsWith(hostIde + "\\", StringComparison.OrdinalIgnoreCase) || f.StartsWith(shared + "\\", StringComparison.OrdinalIgnoreCase)) continue;
            var n = Path.GetFileNameWithoutExtension(f); if (!outside.ContainsKey(n)) outside[n] = f;
        }

        // Unions for lenient lookup.
        var deployUnion = Union(deployed42.Values.Concat(deployedOther.Values.SelectMany(x => x)));
        var hostUnion = Union(host.Values.SelectMany(x => x).Concat(deployedOther.Values.SelectMany(x => x)));

        // ---------- Forward ----------
        int forwardConsumers = 0;
        foreach (var t in hostFiles)
        {
            if (redirectedNames.Contains(t.Item2)) continue;
            using (var pe = new PEReader(File.OpenRead(t.Item1)))
            {
                var md = pe.GetMetadataReader();
                var refs = new Dictionary<EntityHandle, string>();
                var retargets = new Dictionary<EntityHandle, string>();
                foreach (var rh in md.AssemblyReferences)
                {
                    var r = md.GetAssemblyReference(rh); var rn = md.GetString(r.Name);
                    if (sharedNames.Contains(rn))
                    {
                        // A shared dependency: the host binds it and the deployment also redirects it. Record where the
                        // deployment range would send this reference compared with the host's own binding.
                        var rv = r.Version.ToString();
                        var hostTarget = hostRedirects.Concat(inboxRedirects).Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(rn, StringComparison.OrdinalIgnoreCase) && InRange(rv, x.OldVersion)).Select(x => x.NewVersion).FirstOrDefault() ?? rv;
                        var depTarget = (merged ?? deployRedirects).Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(rn, StringComparison.OrdinalIgnoreCase) && InRange(rv, x.OldVersion)).Select(x => x.NewVersion).FirstOrDefault();
                        if (depTarget != null && depTarget != hostTarget)
                        {
                            Count("shared.retargetCandidates");
                            string key = rn + " " + rv + " host->" + hostTarget + (merged != null ? " merged->" : " deployment-range->") + depTarget;
                            SortedSet<string> cs; if (!SharedRetargets.TryGetValue(key, out cs)) SharedRetargets[key] = cs = new SortedSet<string>(StringComparer.OrdinalIgnoreCase); cs.Add(t.Item2);
                            retargets[(EntityHandle)rh] = rn + "@" + depTarget;
                        }
                        continue;
                    }
                    if (!redirectedNames.Contains(rn)) continue;
                    refs[(EntityHandle)rh] = rn;
                    var v = r.Version.ToString();
                    var covering = deployRedirects.Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(rn, StringComparison.OrdinalIgnoreCase) && InRange(v, x.OldVersion)).ToList();
                    if (covering.Count == 0) Add("forward", "REDIRECT-RANGE-MISS", t.Item2, t.Item1, rn, "references " + v + "; no deployment redirect range covers it");
                    else Count("forward.referenceVersionsCovered");
                }
                if (retargets.Count > 0)
                {
                    // Check this consumer's types and members against the copy the deployment range would bind.
                    var names = new Dictionary<EntityHandle, string>();
                    foreach (var kv in retargets) names[kv.Key] = kv.Value;
                    CheckReferences("shared-retarget", md, t.Item2, t.Item1, names, key =>
                    {
                        // "name@version" selects the retarget copy; a plain name (a type-forward target) selects every copy.
                        var parts = key.Split('@'); var l = new List<AsmInfo>(); List<AsmInfo> x;
                        string version = parts.Length > 1 ? parts[1] : null;
                        if (hostAll.TryGetValue(parts[0], out x)) l.AddRange(x.Where(a => version == null || a.Version == version));
                        if (deployedOther.TryGetValue(parts[0], out x)) l.AddRange(x.Where(a => version == null || a.Version == version));
                        return l;
                    }, null, null);
                }
                if (refs.Count == 0) continue;
                forwardConsumers++;
                CheckReferences("forward", md, t.Item2, t.Item1, refs, name => deployed42.ContainsKey(name) ? new List<AsmInfo> { deployed42[name] } : (deployedOther.ContainsKey(name) ? deployedOther[name] : new List<AsmInfo>()), deployUnion, null);
            }
        }
        Count("forward.consumers", forwardConsumers);

        // ---------- Reverse ----------
        int reverseConsumers = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var versionLines = new SortedDictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in deployedFiles42)
        {
            using (var pe = new PEReader(File.OpenRead(f)))
            {
                var md = pe.GetMetadataReader(); var self = md.GetString(md.GetAssemblyDefinition().Name);
                if (!seen.Add(self)) continue;
                var tfm = TargetFramework(md);
                bool netCore = tfm != null && tfm.StartsWith(".NETCoreApp", StringComparison.Ordinal);
                if (netCore) Count("reverse.netCoreConsumers");
                var refs = new Dictionary<EntityHandle, string>();
                foreach (var rh in md.AssemblyReferences)
                {
                    var r = md.GetAssemblyReference(rh); var rn = md.GetString(r.Name); var v = r.Version.ToString();
                    if (deployed42.ContainsKey(rn)) continue;
                    bool framework = Framework.Contains(rn) || rn.StartsWith("System.", StringComparison.Ordinal);
                    // A .NET (Core) assembly gets System.* and other framework assemblies from its runtime, not from
                    // the Visual Studio installation; devenv.exe binding does not apply to it.
                    if (netCore && (framework || rn == "Microsoft.Win32.Registry")) { Count("reverse.netCoreRuntimeReferences"); continue; }
                    // Binding evidence for every non-framework reference, and for System.* names that the host redirects.
                    var evidence = Binding(rn, v, hostRedirects, inboxRedirects, deployRedirects, host, deployedOther);
                    if (framework && evidence.Item1 == "none") { Count("reverse.frameworkReferencesSkipped"); continue; }
                    SortedSet<string> vs; if (!versionLines.TryGetValue(rn, out vs)) versionLines[rn] = vs = new SortedSet<string>(StringComparer.Ordinal);
                    vs.Add(v + " -> " + evidence.Item1 + (evidence.Item2.Length > 0 ? " (" + evidence.Item2 + ")" : ""));
                    if (!host.ContainsKey(rn) && !deployedOther.ContainsKey(rn))
                    {
                        string where;
                        if (outside.TryGetValue(rn, out where)) Add("reverse", "MISSING-ASSEMBLY", self, f, rn, v + " not under Common7\\IDE; found outside the scan root at " + where, "OutsideScanRoot");
                        else if (!framework) Add("reverse", "MISSING-ASSEMBLY", self, f, rn, v + " not found under the installation root");
                        continue;
                    }
                    if (evidence.Item1 == "unsatisfied") Add("reverse", "VERSION-UNSATISFIED", self, f, rn, v + ": " + evidence.Item2);
                    else if (evidence.Item1 == "unproven") Add("reverse", "BINDING-UNPROVEN", self, f, rn, v + ": " + evidence.Item2, "Advisory");
                    if (!framework) refs[(EntityHandle)rh] = rn;
                }
                if (refs.Count == 0) continue;
                reverseConsumers++;
                CheckReferences("reverse", md, self, f, refs, name => { var l = new List<AsmInfo>(); List<AsmInfo> x; if (host.TryGetValue(name, out x)) l.AddRange(x); if (deployedOther.TryGetValue(name, out x)) l.AddRange(x); return l; }, hostUnion, null);
            }
        }
        Count("reverse.consumers", reverseConsumers);

        // ---------- MEF ----------
        var allUnion = Union(deployed42.Values.Concat(deployedOther.Values.SelectMany(x => x)).Concat(host.Values.SelectMany(x => x)));
        foreach (var a in deployed42.Values) ScanMef(a, allUnion);

        // ---------- Output ----------
        MergedKnown = merged != null;
        foreach (var fd in Findings) if (fd.Classification == null) fd.Classification = Classify(fd);
        int blocking = Findings.Count(x => x.Classification == "Blocking");
        int razor = Findings.Count(x => x.Classification == "BoundedKnownLimitation:Razor");
        int outsideRoot = Findings.Count(x => x.Classification == "OutsideScanRoot");
        int advisory = Findings.Count(x => x.Classification.StartsWith("Advisory", StringComparison.Ordinal));
        int outOfProcess = Findings.Count(x => x.Classification == "OutOfProcessComponent");

        var o = new List<string>();
        o.Add("# HostCompatScan " + ToolVersion + " started " + started);
        o.Add("SUMMARY blocking=" + blocking + " boundedRazor=" + razor + " outsideScanRoot=" + outsideRoot + " outOfProcess=" + outOfProcess + " advisory=" + advisory + " findings=" + Findings.Count + " mergedConfig=" + (mergedPath ?? "none"));
        o.Add("installation=" + installRoot);
        o.Add("deployment=" + deployRoot);
        o.Add("## counts");
        foreach (var kv in Counts.OrderBy(k => k.Key, StringComparer.Ordinal)) o.Add("  " + kv.Key + "=" + kv.Value);
        o.Add("## findings");
        foreach (var g in Findings.GroupBy(x => x.Classification).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            o.Add("### " + g.Key + " (" + g.Count() + ")");
            foreach (var fd in g) o.Add("  [" + fd.Direction + "] " + fd.Kind + " consumer=" + fd.Consumer + " target=" + fd.Target + " :: " + fd.Detail + " @ " + fd.ConsumerPath);
        }
        o.Add("## host devenv.exe.config binding redirects (all entries)");
        foreach (var r in hostRedirects.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)) o.Add("  " + r.Kind + " " + r.Name + " " + r.OldVersion + " -> " + r.NewVersion + (r.CodeBase != null ? " codeBase=" + r.CodeBase : ""));
        o.Add("## StreamJsonRpc binding entries (devenv.exe.config and in-box pkgdef)");
        foreach (var r in hostRedirects.Concat(inboxRedirects).Where(x => x.Name.Equals("StreamJsonRpc", StringComparison.OrdinalIgnoreCase))) o.Add("  " + r.Source + " " + r.Kind + " " + r.OldVersion + " -> " + r.NewVersion + (r.CodeBase != null ? " codeBase=" + r.CodeBase : ""));
        o.Add("## deployment pkgdef redirects");
        foreach (var r in deployRedirects.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)) o.Add("  " + r.Kind + " " + r.Name + " " + r.OldVersion + " -> " + r.NewVersion + " codeBase=" + r.CodeBase + " (" + r.Source.Substring(deployRoot.Length) + ")");
        o.Add("## shared dependencies (the host binds them and the deployment also redirects them)");
        foreach (var n in sharedNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var hostSide = string.Join(" | ", hostRedirects.Concat(inboxRedirects).Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(n, StringComparison.OrdinalIgnoreCase)).Select(x => x.OldVersion + "->" + x.NewVersion).Distinct());
            var depSide = string.Join(" | ", deployRedirects.Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(n, StringComparison.OrdinalIgnoreCase)).Select(x => x.OldVersion + "->" + x.NewVersion).Distinct());
            o.Add("  " + n + ": host[" + hostSide + "] deployment[" + depSide + "]");
        }
        o.Add("## shared dependency references the deployment range would retarget (consumers checked against the retarget copy above as [shared-retarget])");
        foreach (var kv in SharedRetargets) o.Add("  " + kv.Key + ": " + kv.Value.Count + " consumer(s): " + string.Join(", ", kv.Value));
        o.Add("## reverse: referenced versions -> binding evidence");
        foreach (var kv in versionLines) o.Add("  " + kv.Key + ": " + string.Join("; ", kv.Value));
        o.Add("## limitations");
        o.Add("  Static metadata only. Runtime MEF composition, ServiceHub process compatibility, AppDomain assembly-resolve handlers, load contexts, and NGEN/R2R images are not evaluated.");
        o.Add("  Member matching is by full signature with type names (assembly scope ignored); members are also searched on base types by name across all indexed assemblies.");
        o.Add("  Reverse lookup is a lenient union of all host copies of a name; enum arguments of external enum types in MEF attributes are decoded as Int32.");
        o.Add("  Visual Studio merges .pkgdef binding entries into a per-hive devenv.exe.config when the hive is configured; that merge is not reproduced here. Shared dependencies are reported with both bindings, and references the deployment range would retarget are checked against the retarget copy.");
        File.WriteAllLines(outText, o, new UTF8Encoding(false));

        var j = new StringBuilder();
        j.Append("{\n");
        j.Append("  \"tool\": \"HostCompatScan\", \"toolVersion\": \"" + ToolVersion + "\", \"startedAt\": " + Q(started) + ", \"finishedAt\": " + Q(DateTime.Now.ToString("o")) + ",\n");
        j.Append("  \"installationRoot\": " + Q(installRoot) + ", \"deploymentRoot\": " + Q(deployRoot) + ",\n");
        j.Append("  \"blocking\": " + blocking + ", \"boundedRazor\": " + razor + ", \"outsideScanRoot\": " + outsideRoot + ", \"outOfProcess\": " + outOfProcess + ", \"advisory\": " + advisory + ", \"findingCount\": " + Findings.Count + ", \"mergedConfig\": " + Q(mergedPath) + ",\n");
        j.Append("  \"counts\": {" + string.Join(", ", Counts.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => Q(k.Key) + ": " + k.Value)) + "},\n");
        j.Append("  \"findings\": [\n");
        j.Append(string.Join(",\n", Findings.Select(fd => "    {\"direction\": " + Q(fd.Direction) + ", \"kind\": " + Q(fd.Kind) + ", \"classification\": " + Q(fd.Classification) + ", \"consumer\": " + Q(fd.Consumer) + ", \"consumerPath\": " + Q(fd.ConsumerPath) + ", \"target\": " + Q(fd.Target) + ", \"detail\": " + Q(fd.Detail) + "}")));
        j.Append("\n  ]\n}\n");
        File.WriteAllText(outJson, j.ToString(), new UTF8Encoding(false));
        Console.WriteLine(o[1]);
        return 0;
    }

    static bool MergedKnown;
    static List<Redirect> MergedConfig;
    static string Classify(Finding f)
    {
        string all = (f.Consumer ?? "") + " " + (f.ConsumerPath ?? "") + " " + (f.Target ?? "") + " " + (f.Detail ?? "");
        if (all.IndexOf("Razor", StringComparison.Ordinal) >= 0) return "BoundedKnownLimitation:Razor";
        // MSBuildWorkspace build hosts run in their own process with their own configuration and dependency copies;
        // devenv.exe binding redirects do not apply to them.
        if ((f.ConsumerPath ?? "").IndexOf("\\BuildHost-", StringComparison.OrdinalIgnoreCase) >= 0) return "OutOfProcessComponent";
        if (f.Direction == "shared-retarget" && !MergedKnown) return "Advisory:BindingMergeUnknown";
        return "Blocking";
    }

    static void Add(string direction, string kind, string consumer, string path, string target, string detail, string classification = null)
    {
        Findings.Add(new Finding { Direction = direction, Kind = kind, Consumer = consumer, ConsumerPath = path, Target = target, Detail = detail, Classification = classification });
    }
    static void Add(Dictionary<string, List<AsmInfo>> d, AsmInfo a) { List<AsmInfo> l; if (!d.TryGetValue(a.Name, out l)) d[a.Name] = l = new List<AsmInfo>(); l.Add(a); }

    static Dictionary<string, List<TypeInfo>> Union(IEnumerable<AsmInfo> asms)
    {
        var u = new Dictionary<string, List<TypeInfo>>(StringComparer.Ordinal);
        foreach (var a in asms) foreach (var kv in a.Types) { List<TypeInfo> l; if (!u.TryGetValue(kv.Key, out l)) u[kv.Key] = l = new List<TypeInfo>(); l.Add(kv.Value); }
        return u;
    }

    // Checks every type and member reference into the given assembly references.
    static void CheckReferences(string direction, MetadataReader md, string self, string path, Dictionary<EntityHandle, string> refs, Func<string, List<AsmInfo>> providers, Dictionary<string, List<TypeInfo>> union, object unused)
    {
        var owners = new Dictionary<TypeReferenceHandle, Tuple<string, string>>();
        foreach (var trh in md.TypeReferences)
        {
            string asm; var full = RefFullName(md, trh, refs, out asm); if (asm == null) continue;
            owners[trh] = Tuple.Create(asm, full);
            Count(direction + ".typeRefsChecked");
            var list = providers(asm);
            bool found = false;
            foreach (var a in list)
            {
                if (a.Types.ContainsKey(full)) { found = true; break; }
                string target;
                if (a.Forwarded.TryGetValue(full, out target))
                {
                    Count(direction + ".typeForwardsFollowed");
                    var tl = providers(target);
                    if (tl.Any(x => x.Types.ContainsKey(full)) || (union != null && union.ContainsKey(full))) { found = true; break; }
                    if (IsFramework(target)) { Count(direction + ".typeForwardsToFramework"); found = true; break; }
                    Add(direction, "FORWARDED-TYPE-UNRESOLVED", self, path, asm, full + " forwarded to " + target);
                    found = true; break;
                }
            }
            if (!found && union != null && union.ContainsKey(full)) { found = true; Count(direction + ".typesFoundOnlyInOtherAssembly"); }
            if (!found && list.Count == 0) { Add(direction, "PROVIDER-NOT-FOUND", self, path, asm, full); continue; }
            if (!found) Add(direction, "MISSING-TYPE", self, path, asm, full);
        }
        var sp = new SigProvider(md);
        foreach (var mrh in md.MemberReferences)
        {
            var mr = md.GetMemberReference(mrh);
            TypeReferenceHandle parent;
            if (mr.Parent.Kind == HandleKind.TypeReference) parent = (TypeReferenceHandle)mr.Parent;
            else if (mr.Parent.Kind == HandleKind.TypeSpecification)
            {
                var ts = md.GetTypeSpecification((TypeSpecificationHandle)mr.Parent); var br = md.GetBlobReader(ts.Signature);
                var h = GenericOwner(ref br); if (h.IsNil || h.Kind != HandleKind.TypeReference) continue; parent = (TypeReferenceHandle)h;
            }
            else continue;
            Tuple<string, string> owner; if (!owners.TryGetValue(parent, out owner)) continue;
            string key, shape;
            MemberKey(md, mr, sp, out key, out shape);
            Count(direction + ".memberRefsChecked");
            List<TypeInfo> types;
            var exact = providers(owner.Item1).Where(a => a.Types.ContainsKey(owner.Item2)).Select(a => a.Types[owner.Item2]).ToList();
            if (union == null) { if (exact.Count == 0) continue; types = exact; }
            else if (!union.TryGetValue(owner.Item2, out types)) continue; // reported as MISSING-TYPE
            bool sig = false, shp = false;
            foreach (var t in Walk(types, union ?? new Dictionary<string, List<TypeInfo>>())) { if (t.Members.Contains(key)) { sig = true; break; } if (t.Shapes.Contains(shape)) shp = true; }
            if (sig) continue;
            if (shp) Add(direction, "SIGNATURE-MISMATCH", self, path, owner.Item1, owner.Item2 + "::" + key);
            else Add(direction, "MISSING-MEMBER", self, path, owner.Item1, owner.Item2 + "::" + key);
        }
    }

    static IEnumerable<TypeInfo> Walk(List<TypeInfo> start, Dictionary<string, List<TypeInfo>> union)
    {
        var queue = new Queue<TypeInfo>(start); var visited = new HashSet<TypeInfo>(); int guard = 0;
        while (queue.Count > 0 && guard++ < 400)
        {
            var t = queue.Dequeue(); if (!visited.Add(t)) continue; yield return t;
            List<TypeInfo> b; if (t.BaseType != null && union.TryGetValue(t.BaseType, out b)) foreach (var x in b) queue.Enqueue(x);
        }
    }

    static void MemberKey(MetadataReader md, MemberReference mr, SigProvider sp, out string key, out string shape)
    {
        var name = md.GetString(mr.Name);
        if (mr.GetKind() == MemberReferenceKind.Method)
        {
            var s = mr.DecodeMethodSignature(sp, null);
            key = "M:" + name + "`" + s.GenericParameterCount + "(" + string.Join(",", s.ParameterTypes) + ")" + s.ReturnType;
            shape = "M:" + name + "`" + s.GenericParameterCount + "(" + s.ParameterTypes.Length + ")";
        }
        else { var t = mr.DecodeFieldSignature(sp, null); key = "F:" + name + ":" + t; shape = "F:" + name; }
    }

    static AsmInfo Index(string file, string root)
    {
        using (var pe = new PEReader(File.OpenRead(file)))
        {
            if (!pe.HasMetadata) return null;
            var md = pe.GetMetadataReader(); if (!md.IsAssembly) return null;
            var def = md.GetAssemblyDefinition();
            var a = new AsmInfo { Name = md.GetString(def.Name), Version = def.Version.ToString(), Path = file };
            var sp = new SigProvider(md);
            foreach (var th in md.TypeDefinitions)
            {
                var td = md.GetTypeDefinition(th); var full = FullName(md, td);
                var t = new TypeInfo { Assembly = a.Name, BaseType = BaseName(md, td.BaseType) };
                foreach (var mh in td.GetMethods())
                {
                    var m = md.GetMethodDefinition(mh); var n = md.GetString(m.Name);
                    try
                    {
                        var s = m.DecodeSignature(sp, null);
                        t.Members.Add("M:" + n + "`" + s.GenericParameterCount + "(" + string.Join(",", s.ParameterTypes) + ")" + s.ReturnType);
                        t.Shapes.Add("M:" + n + "`" + s.GenericParameterCount + "(" + s.ParameterTypes.Length + ")");
                    }
                    catch (BadImageFormatException) { Count("index.undecodableSignatures"); }
                }
                foreach (var fh in td.GetFields())
                {
                    var fd = md.GetFieldDefinition(fh); var n = md.GetString(fd.Name);
                    try { t.Members.Add("F:" + n + ":" + fd.DecodeSignature(sp, null)); } catch (BadImageFormatException) { Count("index.undecodableSignatures"); }
                    t.Shapes.Add("F:" + n);
                }
                a.Types[full] = t;
            }
            foreach (var eh in md.ExportedTypes)
            {
                var et = md.GetExportedType(eh); string ns = md.GetString(et.Namespace), n = md.GetString(et.Name);
                string target = null;
                if (et.Implementation.Kind == HandleKind.AssemblyReference) target = md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)et.Implementation).Name);
                if (target != null) a.Forwarded[ns.Length == 0 ? n : ns + "." + n] = target;
            }
            return a;
        }
    }

    static string BaseName(MetadataReader md, EntityHandle h)
    {
        if (h.IsNil) return null;
        if (h.Kind == HandleKind.TypeDefinition) return FullName(md, md.GetTypeDefinition((TypeDefinitionHandle)h));
        if (h.Kind == HandleKind.TypeReference) { string asm; return RefFullName(md, (TypeReferenceHandle)h, null, out asm); }
        if (h.Kind == HandleKind.TypeSpecification) { var br = md.GetBlobReader(md.GetTypeSpecification((TypeSpecificationHandle)h).Signature); var o = GenericOwner(ref br); return o.IsNil ? null : BaseName(md, o); }
        return null;
    }

    static EntityHandle GenericOwner(ref BlobReader br)
    {
        var c = br.ReadSignatureTypeCode();
        if (c == SignatureTypeCode.GenericTypeInstance) { br.ReadSignatureTypeCode(); return br.ReadTypeHandle(); }
        if (c == SignatureTypeCode.TypeHandle) return br.ReadTypeHandle();
        return default(EntityHandle);
    }
    static string FullName(MetadataReader md, TypeDefinition td)
    {
        var n = md.GetString(td.Name); var d = td.GetDeclaringType();
        if (!d.IsNil) return FullName(md, md.GetTypeDefinition(d)) + "/" + n;
        var ns = md.GetString(td.Namespace); return ns.Length == 0 ? n : ns + "." + n;
    }
    static string RefFullName(MetadataReader md, TypeReferenceHandle h, Dictionary<EntityHandle, string> refs, out string asm)
    {
        var tr = md.GetTypeReference(h); var n = md.GetString(tr.Name); asm = null;
        if (tr.ResolutionScope.Kind == HandleKind.TypeReference) { var outer = RefFullName(md, (TypeReferenceHandle)tr.ResolutionScope, refs, out asm); return outer + "/" + n; }
        if (refs != null && tr.ResolutionScope.Kind == HandleKind.AssemblyReference) { string v; if (refs.TryGetValue(tr.ResolutionScope, out v)) asm = v; }
        var ns = md.GetString(tr.Namespace); return ns.Length == 0 ? n : ns + "." + n;
    }

    // ---------- binding evidence ----------
    static Tuple<string, string> Binding(string name, string version, List<Redirect> config, List<Redirect> inbox, List<Redirect> deploy, Dictionary<string, List<AsmInfo>> host, Dictionary<string, List<AsmInfo>> deployedOther)
    {
        // Host bindings first: for a shared dependency the installation binding is what the Insiders RoslynDev hive's
        // merged devenv.exe.config showed for System.* names (HISTORICAL); deployment-only names fall through to the
        // deployment .pkgdef entries.
        var available = new HashSet<string>(StringComparer.Ordinal);
        List<AsmInfo> l;
        if (host.TryGetValue(name, out l)) foreach (var a in l) available.Add(a.Version);
        if (deployedOther.TryGetValue(name, out l)) foreach (var a in l) available.Add(a.Version);
        var sources = MergedConfig != null ? new[] { Tuple.Create("merged hive devenv.exe.config", MergedConfig) } : new[] { Tuple.Create("devenv.exe.config", config), Tuple.Create("deployment pkgdef", deploy), Tuple.Create("in-box pkgdef", inbox) };
        foreach (var src in sources)
        {
            foreach (var r in src.Item2.Where(x => x.Kind == "bindingRedirect" && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && InRange(version, x.OldVersion)))
            {
                bool target = available.Contains(r.NewVersion) || (r.CodeBase != null && File.Exists(r.CodeBase));
                return Tuple.Create(target ? "redirected" : "unsatisfied", src.Item1 + " " + r.OldVersion + " -> " + r.NewVersion + (target ? "" : "; no copy of " + r.NewVersion + " found"));
            }
        }
        if (available.Contains(version)) return Tuple.Create("exact", "copy with version " + version);
        foreach (var r in (MergedConfig ?? config.Concat(deploy).Concat(inbox).ToList()).Where(x => x.Kind == "codeBase" && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && x.OldVersion == version))
            return Tuple.Create("codeBase", r.Source + " " + r.CodeBase);
        if (available.Count == 0) return Tuple.Create("none", "");
        Version want = Version.Parse(version);
        if (available.Any(v => Version.Parse(v) > want)) return Tuple.Create("unproven", "copies " + string.Join("/", available.OrderBy(x => x)) + "; no redirect or codeBase found for " + version);
        return Tuple.Create("unsatisfied", "only lower copies " + string.Join("/", available.OrderBy(x => x)) + " and no redirect");
    }

    static bool InRange(string version, string range)
    {
        if (string.IsNullOrEmpty(range)) return false;
        Version v; if (!Version.TryParse(version, out v)) return false;
        var parts = range.Split('-');
        Version lo, hi;
        if (parts.Length == 1) return Version.TryParse(parts[0].Trim(), out lo) && v == lo;
        return Version.TryParse(parts[0].Trim(), out lo) && Version.TryParse(parts[1].Trim(), out hi) && v >= lo && v <= hi;
    }

    static List<Redirect> ParseConfig(string path)
    {
        var list = new List<Redirect>();
        var doc = new XmlDocument(); doc.Load(path);
        var ns = new XmlNamespaceManager(doc.NameTable); ns.AddNamespace("b", "urn:schemas-microsoft-com:asm.v1");
        foreach (XmlElement da in doc.SelectNodes("/configuration/runtime/b:assemblyBinding/b:dependentAssembly", ns))
        {
            var id = da.SelectSingleNode("b:assemblyIdentity", ns) as XmlElement; if (id == null) continue;
            var name = id.GetAttribute("name");
            foreach (XmlElement br in da.SelectNodes("b:bindingRedirect", ns)) list.Add(new Redirect { Source = "devenv.exe.config", Kind = "bindingRedirect", Name = name, OldVersion = br.GetAttribute("oldVersion"), NewVersion = br.GetAttribute("newVersion") });
            foreach (XmlElement cb in da.SelectNodes("b:codeBase", ns)) list.Add(new Redirect { Source = "devenv.exe.config", Kind = "codeBase", Name = name, OldVersion = cb.GetAttribute("version"), NewVersion = cb.GetAttribute("version"), CodeBase = ResolveHref(path, cb.GetAttribute("href")) });
        }
        return list;
    }
    static string ResolveHref(string configPath, string href)
    {
        if (string.IsNullOrEmpty(href)) return null;
        Uri u; if (Uri.TryCreate(href, UriKind.Absolute, out u) && u.IsFile) return u.LocalPath;
        try { return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(configPath), href.Replace('/', '\\'))); } catch (Exception) { return href; }
    }

    static readonly Regex Section = new Regex(@"^\s*\[(?<s>.+)\]\s*$");
    static readonly Regex Value = new Regex("^\\s*\"(?<k>[^\"]+)\"\\s*=\\s*\"(?<v>[^\"]*)\"");
    static IEnumerable<Redirect> ParsePkgdef(string file, string root, string origin)
    {
        var result = new List<Redirect>();
        string[] lines;
        try { lines = File.ReadAllLines(file); } catch (IOException) { Count(origin + ".pkgdefReadErrors"); return result; }
        string kind = null; var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Action flush = () =>
        {
            if (kind != null && values.ContainsKey("name"))
            {
                string cb; values.TryGetValue("codeBase", out cb);
                if (cb != null) cb = cb.Replace("$PackageFolder$", Path.GetDirectoryName(file)).Replace("\\\\", "\\");
                string ov, nv, ver; values.TryGetValue("oldVersion", out ov); values.TryGetValue("newVersion", out nv); values.TryGetValue("version", out ver);
                if (kind == "bindingRedirect") result.Add(new Redirect { Source = file, Kind = kind, Name = values["name"], OldVersion = ov, NewVersion = nv, CodeBase = (cb != null && cb.Contains("$")) ? null : cb });
                else result.Add(new Redirect { Source = file, Kind = kind, Name = values["name"], OldVersion = ver, NewVersion = ver, CodeBase = (cb != null && cb.Contains("$")) ? null : cb });
            }
            values.Clear();
        };
        foreach (var line in lines)
        {
            var m = Section.Match(line);
            if (m.Success)
            {
                flush();
                var s = m.Groups["s"].Value;
                kind = s.IndexOf("\\RuntimeConfiguration\\dependentAssembly\\bindingRedirection\\", StringComparison.OrdinalIgnoreCase) >= 0 ? "bindingRedirect"
                     : s.IndexOf("\\RuntimeConfiguration\\dependentAssembly\\codeBase\\", StringComparison.OrdinalIgnoreCase) >= 0 ? "codeBase" : null;
                continue;
            }
            if (kind == null) continue;
            var v = Value.Match(line); if (v.Success) values[v.Groups["k"].Value] = v.Groups["v"].Value;
        }
        flush();
        return result;
    }

    // ---------- MEF ----------
    static void ScanMef(AsmInfo a, Dictionary<string, List<TypeInfo>> union)
    {
        using (var pe = new PEReader(File.OpenRead(a.Path)))
        {
            var md = pe.GetMetadataReader(); var cp = new AttrProvider(md);
            foreach (var ch in md.CustomAttributes)
            {
                var ca = md.GetCustomAttribute(ch);
                string attr = AttributeTypeName(md, ca);
                if (attr == null || attr.IndexOf("Export", StringComparison.Ordinal) < 0) continue;
                Count("mef.exportAttributes");
                CustomAttributeValue<string> value;
                try { value = ca.DecodeValue(cp); }
                catch (Exception) { Count("mef.undecodableAttributes"); continue; }
                foreach (var arg in value.FixedArguments.Concat(value.NamedArguments.Select(n => new CustomAttributeTypedArgument<string>(n.Type, n.Value))))
                {
                    if (arg.Type == "System.String" && arg.Value is string) Count("mef.contractStrings");
                    if (arg.Type != "System.Type" || !(arg.Value is string)) continue;
                    Count("mef.contractTypesChecked");
                    var tn = NormalizeTypeName((string)arg.Value);
                    if (!union.ContainsKey(tn)) Add("mef", "MEF-CONTRACT-TYPE-UNRESOLVED", a.Name, a.Path, attr, (string)arg.Value);
                }
            }
        }
    }
    static string TargetFramework(MetadataReader md)
    {
        foreach (var ch in md.GetAssemblyDefinition().GetCustomAttributes())
        {
            var ca = md.GetCustomAttribute(ch);
            if (AttributeTypeName(md, ca) != "System.Runtime.Versioning.TargetFrameworkAttribute") continue;
            try { var v = ca.DecodeValue(new AttrProvider(md)); if (v.FixedArguments.Length > 0) return v.FixedArguments[0].Value as string; } catch (Exception) { return null; }
        }
        return null;
    }
    static string AttributeTypeName(MetadataReader md, CustomAttribute ca)
    {
        EntityHandle t;
        if (ca.Constructor.Kind == HandleKind.MemberReference) t = md.GetMemberReference((MemberReferenceHandle)ca.Constructor).Parent;
        else if (ca.Constructor.Kind == HandleKind.MethodDefinition) t = md.GetMethodDefinition((MethodDefinitionHandle)ca.Constructor).GetDeclaringType();
        else return null;
        return BaseName(md, t);
    }
    static string NormalizeTypeName(string serialized)
    {
        // "Ns.Outer+Inner`1[[Arg, Asm]], Asm, Version=..." -> "Ns.Outer/Inner`1"
        var sb = new StringBuilder(); int depth = 0;
        foreach (var c in serialized)
        {
            if (c == '[') { depth++; continue; }
            if (c == ']') { depth--; continue; }
            if (depth > 0) continue;
            if (c == ',') break;
            sb.Append(c == '+' ? '/' : c);
        }
        return sb.ToString().Trim();
    }

    static string Q(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder("\"");
        foreach (var c in s)
        {
            if (c == '"') sb.Append("\\\""); else if (c == '\\') sb.Append("\\\\"); else if (c < 32 || c > 126) sb.Append("\\u" + ((int)c).ToString("x4")); else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    // Signature types as name strings (assembly scope ignored).
    sealed class SigProvider : ISignatureTypeProvider<string, object>
    {
        readonly MetadataReader md; public SigProvider(MetadataReader m) { md = m; }
        public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', Math.Max(0, s.Rank - 1)) + "]";
        public string GetByReferenceType(string e) => e + "&";
        public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr(" + string.Join(",", s.ParameterTypes) + ")" + s.ReturnType;
        public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
        public string GetGenericMethodParameter(object c, int i) => "!!" + i;
        public string GetGenericTypeParameter(object c, int i) => "!" + i;
        public string GetModifiedType(string m, string u, bool r) => u + (r ? " modreq(" : " modopt(") + m + ")";
        public string GetPinnedType(string e) => e + " pinned";
        public string GetPointerType(string e) => e + "*";
        public string GetPrimitiveType(PrimitiveTypeCode t) => Prim(t);
        public string GetSZArrayType(string e) => e + "[]";
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => FullName(r, r.GetTypeDefinition(h));
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) { string asm; return RefFullName(r, h, null, out asm); }
        public string GetTypeFromSpecification(MetadataReader r, object c, TypeSpecificationHandle h, byte k) => r.GetTypeSpecification(h).DecodeSignature(this, c);
    }
    static string Prim(PrimitiveTypeCode t)
    {
        switch (t)
        {
            case PrimitiveTypeCode.Boolean: return "System.Boolean"; case PrimitiveTypeCode.Byte: return "System.Byte"; case PrimitiveTypeCode.Char: return "System.Char";
            case PrimitiveTypeCode.Double: return "System.Double"; case PrimitiveTypeCode.Int16: return "System.Int16"; case PrimitiveTypeCode.Int32: return "System.Int32";
            case PrimitiveTypeCode.Int64: return "System.Int64"; case PrimitiveTypeCode.IntPtr: return "System.IntPtr"; case PrimitiveTypeCode.Object: return "System.Object";
            case PrimitiveTypeCode.SByte: return "System.SByte"; case PrimitiveTypeCode.Single: return "System.Single"; case PrimitiveTypeCode.String: return "System.String";
            case PrimitiveTypeCode.TypedReference: return "System.TypedReference"; case PrimitiveTypeCode.UInt16: return "System.UInt16"; case PrimitiveTypeCode.UInt32: return "System.UInt32";
            case PrimitiveTypeCode.UInt64: return "System.UInt64"; case PrimitiveTypeCode.UIntPtr: return "System.UIntPtr"; case PrimitiveTypeCode.Void: return "System.Void";
            default: return t.ToString();
        }
    }
    sealed class AttrProvider : ICustomAttributeTypeProvider<string>
    {
        readonly MetadataReader md; public AttrProvider(MetadataReader m) { md = m; }
        public string GetPrimitiveType(PrimitiveTypeCode t) => Prim(t);
        public string GetSystemType() => "System.Type";
        public string GetSZArrayType(string e) => e + "[]";
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => FullName(r, r.GetTypeDefinition(h));
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) { string asm; return RefFullName(r, h, null, out asm); }
        public string GetTypeFromSerializedName(string n) => NormalizeTypeName(n);
        public PrimitiveTypeCode GetUnderlyingEnumType(string t) { Count("mef.enumAssumedInt32"); return PrimitiveTypeCode.Int32; }
        public bool IsSystemType(string t) => t == "System.Type";
    }
}
