// J365 IntunePSApp - Catalog Builder
// Builds the application database (catalog.json.gz) from the public repository microsoft/winget-pkgs
// (MIT licence), keeping only the newest version of each package and merging catalog/curated.json.
// The repository is streamed as a tarball: nothing is cloned and nothing is written to disk but the result.
//
// Usage:
//   dotnet run --project tools/CatalogBuilder -c Release -- --out out [--curated catalog/curated.json] [--source <url|file.tar.gz>]
//
// Catalog schema 2 (compact keys, see the classes at the end of this file):
//   d   = short description (default locale, usually English)      dpt = Portuguese description, when the manifest has one
//   dep = package dependencies declared by the manifest (winget ids): on the application when they apply to every
//         installer, on one installer when they are specific to it (for example the x64 or the arm64 runtime)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using YamlDotNet.Serialization;

namespace J365.CatalogBuilder;

public static class Program
{
    private const string DefaultSource = "https://codeload.github.com/microsoft/winget-pkgs/tar.gz/refs/heads/master";
    /// <summary>Versions kept per package: the newest is the entry; the next ones are where it falls back when its links are gone.</summary>
    private const int KeptVersions = 4;

    public static async Task<int> Main(string[] args)
    {
        string outDir = Arg(args, "--out") ?? "out";
        string source = Arg(args, "--source") ?? DefaultSource;
        string curatedPath = Arg(args, "--curated");
        Directory.CreateDirectory(outDir);
        var sw = Stopwatch.StartNew();

        Console.WriteLine($"Source: {source}");
        // The newest versions of each package, newest first.
        var versions = new Dictionary<string, List<VersionDir>>(StringComparer.OrdinalIgnoreCase);
        string commit = null;
        long entries = 0, dirs = 0;

        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(60) })
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd("J365-IntunePSApp-CatalogBuilder/3.0.10");
            Stream input = source.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? await http.GetStreamAsync(source)
                : File.OpenRead(source);
            using var gz = new GZipStream(input, CompressionMode.Decompress);
            using var tar = new TarReader(gz, leaveOpen: false);

            string currentDir = null;
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            void Flush()
            {
                if (currentDir == null || files.Count == 0) return;
                dirs++;
                var segs = currentDir.Split('/');
                if (segs.Length < 3) return; // letter/publisher/.../version
                string version = segs[^1];
                string id = string.Join('.', segs.Skip(1).Take(segs.Length - 2));
                if (!versions.TryGetValue(id, out var list)) versions[id] = list = new List<VersionDir>(1);
                int at = list.FindIndex(v => VersionCompare(version, v.Version) > 0);
                if (at < 0 && list.Count >= KeptVersions) return;
                var entry = new VersionDir { Id = id, Version = version, Files = new Dictionary<string, string>(files) };
                if (at < 0) list.Add(entry); else list.Insert(at, entry);
                if (list.Count > KeptVersions) list.RemoveAt(list.Count - 1);
            }

            TarEntry e;
            while ((e = tar.GetNextEntry()) != null)
            {
                entries++;
                if (e is PaxGlobalExtendedAttributesTarEntry g)
                {
                    if (g.GlobalExtendedAttributes.TryGetValue("comment", out var c)) commit = c;
                    continue;
                }
                if (e.EntryType != TarEntryType.RegularFile && e.EntryType != TarEntryType.V7RegularFile) continue;
                string name = e.Name;
                int mi = name.IndexOf("/manifests/", StringComparison.Ordinal);
                if (mi < 0 || !name.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)) continue;
                string rel = name[(mi + 11)..];
                int slash = rel.LastIndexOf('/');
                if (slash <= 0) continue;
                string dir = rel[..slash];
                if (!string.Equals(dir, currentDir, StringComparison.Ordinal))
                {
                    Flush();
                    currentDir = dir;
                    files.Clear();
                }
                if (e.DataStream == null) continue;
                using var sr = new StreamReader(e.DataStream, Encoding.UTF8);
                files[rel[(slash + 1)..]] = sr.ReadToEnd();
                if (entries % 50000 == 0) Console.WriteLine($"  {entries:N0} entries read, {versions.Count:N0} packages ({sw.Elapsed:mm\\:ss})");
            }
            Flush();
        }
        Console.WriteLine($"Read finished: {entries:N0} entries, {dirs:N0} versions, {versions.Count:N0} packages ({sw.Elapsed:mm\\:ss}).");

        Dictionary<string, CuratedEntry> curated = new(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(curatedPath) && File.Exists(curatedPath))
        {
            var cf = JsonSerializer.Deserialize<CuratedFile>(File.ReadAllText(curatedPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (cf?.Apps != null) foreach (var kv in cf.Apps) curated[kv.Key] = kv.Value;
            Console.WriteLine($"Curated list: {curated.Count} applications with extra knowledge.");
        }

        var deserializer = new DeserializerBuilder().IgnoreUnmatchedProperties().Build();
        var apps = new List<CatalogApp>(versions.Count);
        int errors = 0;
        foreach (var kv in versions)
        {
            var vd = kv.Value[0];
            try
            {
                var app = BuildApp(vd, deserializer);
                if (app == null) continue;
                if (!string.Equals(app.Id, kv.Key, StringComparison.OrdinalIgnoreCase) && !versions.ContainsKey(app.Id))
                    versions[app.Id] = kv.Value;
                if (curated.TryGetValue(app.Id, out var x)) app.Extra = x;
                apps.Add(app);
            }
            catch (Exception ex)
            {
                errors++;
                if (errors <= 20) Console.WriteLine($"  [warning] {vd.Id} {vd.Version}: {ex.Message}");
            }
        }
        // The links: every installer the application can package is asked whether it still gives the file. When no link
        // of the newest version does, the newest earlier version whose link works takes its place; when none works, the
        // installers keep the answer ("g") and the application offers the vendor's page instead of a download that fails.
        LinkReport links = null;
        if (!args.Contains("--no-link-check", StringComparer.OrdinalIgnoreCase))
            links = await CheckLinksAsync(apps, versions, deserializer, sw);

        apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

        // A curated id that matches no package is dead weight (the package was renamed or removed): say so in the log.
        var known = new HashSet<string>(apps.Select(a => a.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var id in curated.Keys.Where(k => !known.Contains(k)).OrderBy(k => k))
            Console.WriteLine($"  [warning] curated.json: \"{id}\" is not a package of the source any more.");
        // A curated name that no longer matches what the installers register in "Installed apps" breaks the detection and
        // the removal of earlier versions of every package of that application (.NET 10 dropped the " - " of its name).
        foreach (var app in apps.Where(a => !string.IsNullOrWhiteSpace(a.Extra?.NamePattern)))
        {
            var names = (app.Installers ?? new List<CatalogInstaller>()).SelectMany(i => i.Arp ?? new List<ArpEntry>())
                .Select(e => e.DisplayName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count == 0) continue;
            var rx = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(app.Extra.NamePattern.Replace("`[", "[").Replace("`]", "]"))
                .Replace(@"\*", ".*").Replace(@"\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!names.Any(rx.IsMatch))
                Console.WriteLine($"  [warning] curated.json: \"{app.Id}\" namePattern \"{app.Extra.NamePattern}\" matches none of the registered names ({string.Join("; ", names.Take(3))}).");
        }

        var catalog = new CatalogFile
        {
            Schema = 2,
            Generated = DateTime.UtcNow,
            Source = "microsoft/winget-pkgs",
            Commit = commit,
            Count = apps.Count,
            Apps = apps
        };
        var opts = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = false
        };
        string gzPath = Path.Combine(outDir, "catalog.json.gz");
        using (var fs = File.Create(gzPath))
        using (var gzOut = new GZipStream(fs, CompressionLevel.SmallestSize))
        {
            await JsonSerializer.SerializeAsync(gzOut, catalog, opts);
        }
        var meta = new
        {
            schema = 2, generated = catalog.Generated, count = catalog.Count, source = catalog.Source, commit, sizeBytes = new FileInfo(gzPath).Length,
            links = links == null ? null : new { asked = links.Links, gone = links.Gone, unknown = links.Unknown, fellBack = links.FellBack, unavailable = links.Unavailable, applied = links.Applied }
        };
        File.WriteAllText(Path.Combine(outDir, "catalog-meta.json"), JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true }));
        int withDeps = apps.Count(a => a.Dependencies != null || a.Installers.Any(i => i.Dependencies != null && i.Dependencies.Count > 0)), withPt = apps.Count(a => a.DescriptionPt != null);
        Console.WriteLine($"Catalog: {apps.Count:N0} applications ({withDeps:N0} with dependencies, {withPt:N0} with a Portuguese description), {errors} errors, {new FileInfo(gzPath).Length / 1024.0 / 1024.0:N1} MB compressed ({sw.Elapsed:mm\\:ss}).");
        if (apps.Count < 1000) { Console.WriteLine("ERROR: the catalog is suspiciously small; refusing to publish it."); return 1; }
        return 0;
    }

    // ------------------------------------------------------------------ links

    private static readonly HashSet<string> PackagedTypes = new(StringComparer.OrdinalIgnoreCase) { "exe", "msi", "wix", "inno", "nullsoft", "burn" };

    /// <summary>The installers the application packages (the others are never downloaded by it).</summary>
    public static List<CatalogInstaller> Packaged(CatalogApp app)
        => (app?.Installers ?? new List<CatalogInstaller>()).Where(i => PackagedTypes.Contains(i.Type ?? "") && !string.IsNullOrWhiteSpace(i.Url)).ToList();

    public sealed class LinkReport { public int Links, Gone, Unknown, FellBack, Unavailable; public bool Applied; }

    private static async Task<LinkReport> CheckLinksAsync(List<CatalogApp> apps, Dictionary<string, List<VersionDir>> versions, IDeserializer des, Stopwatch sw)
    {
        using var checker = new LinkChecker();
        var urls = apps.SelectMany(Packaged).Select(i => i.Url).Distinct(StringComparer.Ordinal).ToList();
        Console.WriteLine($"Links: asking {urls.Count:N0} installer links ({sw.Elapsed:mm\\:ss})...");
        await checker.CheckAllAsync(urls, n => Console.WriteLine($"  {n:N0} links asked ({sw.Elapsed:mm\\:ss})"));
        var report = new LinkReport
        {
            Links = urls.Count,
            Gone = urls.Count(u => checker.Known(u).State == LinkChecker.State.Gone),
            Unknown = urls.Count(u => checker.Known(u).State == LinkChecker.State.Unknown)
        };
        Console.WriteLine($"Links: {report.Links:N0} asked, {report.Gone:N0} gone, {report.Unknown:N0} without an answer ({sw.Elapsed:mm\\:ss}).");
        return await ApplyLinksAsync(apps, versions, des, checker, report, sw);
    }

    /// <summary>
    /// Marks the gone links and puts an earlier version in place of a package whose links are all gone. A run whose
    /// network failed must not mark the database: with more than 15% of the links gone, nothing changes.
    /// </summary>
    public static async Task<LinkReport> ApplyLinksAsync(List<CatalogApp> apps, Dictionary<string, List<VersionDir>> versions, IDeserializer des,
        LinkChecker checker, LinkReport report, Stopwatch sw = null)
    {
        if (report.Links == 0 || report.Gone > report.Links * 0.15)
        {
            Console.WriteLine("  [warning] too many links gone: the network of this run is suspect, no link is marked.");
            return report;
        }
        report.Applied = true;
        for (int k = 0; k < apps.Count; k++)
        {
            var app = apps[k];
            var packaged = Packaged(app);
            if (packaged.Count == 0) continue;
            Mark(packaged, checker);
            if (packaged.Any(i => i.Gone == null)) continue;
            CatalogApp replacement = null;
            if (versions != null && versions.TryGetValue(app.Id, out var list))
                foreach (var older in list.Skip(1))
                {
                    CatalogApp candidate;
                    try { candidate = BuildApp(older, des); } catch { continue; }
                    var cp = Packaged(candidate);
                    if (cp.Count == 0) continue;
                    await Task.WhenAll(cp.Select(i => checker.CheckAsync(i.Url)));
                    Mark(cp, checker);
                    if (cp.Any(i => i.Gone == null)) { replacement = candidate; break; }
                }
            if (replacement != null)
            {
                replacement.Extra = app.Extra;
                replacement.FallbackFrom = app.Version;
                apps[k] = replacement;
                report.FellBack++;
            }
            else report.Unavailable++;
        }
        Console.WriteLine($"Links: {report.FellBack:N0} packages use an earlier version whose link works, {report.Unavailable:N0} have no link that works" + (sw == null ? "." : $" ({sw.Elapsed:mm\\:ss})."));
        return report;
    }

    private static void Mark(IEnumerable<CatalogInstaller> installers, LinkChecker checker)
    {
        foreach (var i in installers)
        {
            var (state, detail) = checker.Known(i.Url);
            i.Gone = state == LinkChecker.State.Gone ? detail : null;
        }
    }

    private static string Arg(string[] args, string name)
    {
        int i = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    // ------------------------------------------------------------------ versions

    /// <summary>
    /// Normalizes Win32 comma versions, drops SemVer "+build" metadata, turns numeric digit_digit updates into dots, and
    /// drops a prefix that is not part of the number, as winget does ("v2.7.6" -&gt; "2.7.6", "b12532" -&gt; "12532").
    /// </summary>
    public static string VersionNormalize(string version)
    {
        string v = (version ?? "").Trim();
        int plus = v.IndexOf('+');
        if (plus >= 0) v = v[..plus].TrimEnd();
        if (v.IndexOf(',') >= 0) v = System.Text.RegularExpressions.Regex.Replace(v, @"(?<=\d),\s*(?=\d)", ".");
        if (v.IndexOf('_') >= 0) v = System.Text.RegularExpressions.Regex.Replace(v, @"(?<=\d)_+(?=\d)", ".");
        int digit = -1;
        for (int i = 0; i < v.Length; i++) if (char.IsDigit(v[i])) { digit = i; break; }
        int dot = v.IndexOf('.');
        return digit > 0 && (dot < 0 || digit < dot) ? v.Substring(digit) : v;
    }

    public static int VersionCompare(string a, string b)
    {
        var pa = VersionNormalize(a).Split('.');
        var pb = VersionNormalize(b).Split('.');
        int n = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            string x = i < pa.Length ? pa[i] : "0";
            string y = i < pb.Length ? pb[i] : "0";
            SplitPart(x, out long nx, out string sx);
            SplitPart(y, out long ny, out string sy);
            if (nx != ny) return nx.CompareTo(ny);
            if (sx.Length == 0 && sy.Length > 0) return 1;   // 1.0 > 1.0-beta
            if (sx.Length > 0 && sy.Length == 0) return -1;
            int c = CompareSuffix(sx, sy);
            if (c != 0) return c;
        }
        return 0;
    }

    private static int CompareSuffix(string a, string b)
    {
        int ia = 0, ib = 0;
        while (ia < a.Length && ib < b.Length)
        {
            if (char.IsDigit(a[ia]) && char.IsDigit(b[ib]))
            {
                int sa = ia, sb = ib;
                while (ia < a.Length && char.IsDigit(a[ia])) ia++;
                while (ib < b.Length && char.IsDigit(b[ib])) ib++;
                long.TryParse(a.AsSpan(sa, Math.Min(ia - sa, 18)), out long na);
                long.TryParse(b.AsSpan(sb, Math.Min(ib - sb, 18)), out long nb);
                if (na != nb) return na.CompareTo(nb);
            }
            else
            {
                char ca = char.ToUpperInvariant(a[ia]), cb = char.ToUpperInvariant(b[ib]);
                if (ca != cb) return ca.CompareTo(cb);
                ia++; ib++;
            }
        }
        return a.Length.CompareTo(b.Length);
    }

    private static void SplitPart(string p, out long num, out string suffix)
    {
        int i = 0;
        while (i < p.Length && char.IsDigit(p[i])) i++;
        num = 0;
        if (i > 0) long.TryParse(p.AsSpan(0, Math.Min(i, 18)), out num);
        suffix = p[i..];
    }

    // ------------------------------------------------------------------ manifests

    private static CatalogApp BuildApp(VersionDir vd, IDeserializer des)
    {
        Dictionary<object, object> installerDoc = null, defaultLocale = null, ptLocale = null, enLocale = null;
        foreach (var text in vd.Files.Values)
        {
            Dictionary<object, object> doc;
            try { doc = des.Deserialize<Dictionary<object, object>>(text); }
            catch
            {
                // One malformed translation must not drop the whole package; the installer and default manifests must parse.
                if (text.Contains("ManifestType: locale") || text.Contains("ManifestType: \"locale\"")) continue;
                throw;
            }
            if (doc == null) continue;
            string type = S(doc, "ManifestType");
            switch (type)
            {
                case "singleton": installerDoc = doc; defaultLocale = doc; break;
                case "installer": installerDoc = doc; break;
                case "defaultLocale": defaultLocale = doc; break;
                case "locale":
                    var loc = S(doc, "PackageLocale") ?? "";
                    if (loc.StartsWith("pt", StringComparison.OrdinalIgnoreCase) && (ptLocale == null || loc.Equals("pt-BR", StringComparison.OrdinalIgnoreCase))) ptLocale = doc;
                    if (loc.StartsWith("en", StringComparison.OrdinalIgnoreCase) && (enLocale == null || loc.Equals("en-US", StringComparison.OrdinalIgnoreCase))) enLocale = doc;
                    break;
            }
        }
        if (installerDoc == null || defaultLocale == null) return null;

        // "d" is the English description when the package has one (hundreds of packages have a Chinese, German...
        // default locale and an English translation); "dpt" is the Portuguese one, also when Portuguese is the default.
        string defaultLanguage = S(defaultLocale, "PackageLocale") ?? "";
        string defaultDescription = S(defaultLocale, "ShortDescription");
        string description = defaultLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase)
            ? defaultDescription : S(enLocale, "ShortDescription") ?? defaultDescription;
        string descriptionPt = S(ptLocale, "ShortDescription")
            ?? (defaultLanguage.StartsWith("pt", StringComparison.OrdinalIgnoreCase) ? defaultDescription : null);

        var app = new CatalogApp
        {
            Id = S(installerDoc, "PackageIdentifier") ?? vd.Id,
            Version = S(installerDoc, "PackageVersion") ?? vd.Version,
            Name = S(defaultLocale, "PackageName") ?? vd.Id,
            Publisher = S(defaultLocale, "Publisher"),
            Description = Trim(description ?? descriptionPt, 260),
            DescriptionPt = Trim(descriptionPt, 260),
            Homepage = S(defaultLocale, "PackageUrl") ?? S(defaultLocale, "PublisherUrl"),
            PrivacyUrl = S(defaultLocale, "PrivacyUrl"),
            License = Trim(S(defaultLocale, "License"), 60),
            Moniker = S(defaultLocale, "Moniker"),
        };
        if (app.DescriptionPt == app.Description) app.DescriptionPt = null;
        var dependencies = new List<string>();
        AddDependencies(installerDoc, dependencies);
        var tags = L(defaultLocale, "Tags").Select(t => t?.ToString()).Where(t => !string.IsNullOrWhiteSpace(t)).Take(10).ToList();
        if (tags.Count > 0) app.Tags = tags;

        var installers = new List<CatalogInstaller>();
        foreach (var item in L(installerDoc, "Installers").OfType<Dictionary<object, object>>())
        {
            object Get(string k) => item.TryGetValue(k, out var v) && v != null ? v : (installerDoc.TryGetValue(k, out var r) ? r : null);
            string GetS(string k) => Get(k)?.ToString();

            var inst = new CatalogInstaller
            {
                Arch = GetS("Architecture"),
                Type = GetS("InstallerType")?.ToLowerInvariant(),
                NestedType = GetS("NestedInstallerType")?.ToLowerInvariant(),
                Scope = GetS("Scope"),
                Locale = GetS("InstallerLocale"),
                Url = GetS("InstallerUrl"),
                Sha256 = GetS("InstallerSha256")?.ToUpperInvariant(),
                ProductCode = GetS("ProductCode"),
                Elevation = GetS("ElevationRequirement"),
                UpgradeBehavior = GetS("UpgradeBehavior")?.ToLowerInvariant(),
            };
            if (inst.Type == "msstore" || string.IsNullOrEmpty(inst.Url)) continue;

            var sw = new Dictionary<object, object>();
            if (installerDoc.TryGetValue("InstallerSwitches", out var rs) && rs is Dictionary<object, object> rsd) foreach (var kv in rsd) sw[kv.Key] = kv.Value;
            if (item.TryGetValue("InstallerSwitches", out var isw) && isw is Dictionary<object, object> iswd) foreach (var kv in iswd) sw[kv.Key] = kv.Value;
            inst.Silent = S(sw, "Silent");
            inst.SilentWithProgress = S(sw, "SilentWithProgress");
            inst.Custom = S(sw, "Custom");

            var codes = (Get("InstallerSuccessCodes") as List<object>)?.Select(o => long.TryParse(o?.ToString(), out var c) ? c : (long?)null).Where(c => c.HasValue).Select(c => c.Value).ToList();
            if (codes != null && codes.Count > 0) inst.SuccessCodes = codes;

            var ownDependencies = new List<string>();
            AddDependencies(item, ownDependencies);
            ownDependencies.RemoveAll(d => dependencies.Contains(d, StringComparer.OrdinalIgnoreCase));
            if (ownDependencies.Count > 0) inst.Dependencies = ownDependencies;
            var arp = new List<ArpEntry>();
            foreach (var a in ((Get("AppsAndFeaturesEntries") as List<object>) ?? new List<object>()).OfType<Dictionary<object, object>>())
            {
                var entry = new ArpEntry
                {
                    DisplayName = S(a, "DisplayName"),
                    DisplayVersion = S(a, "DisplayVersion"),
                    Publisher = S(a, "Publisher"),
                    ProductCode = S(a, "ProductCode"),
                    UpgradeCode = S(a, "UpgradeCode"),
                };
                if (entry.DisplayName != null || entry.DisplayVersion != null || entry.ProductCode != null || entry.UpgradeCode != null) arp.Add(entry);
            }
            if (arp.Count > 0) inst.Arp = arp;
            installers.Add(inst);
        }
        if (installers.Count == 0) return null;
        app.Installers = installers;
        dependencies.RemoveAll(d => string.Equals(d, app.Id, StringComparison.OrdinalIgnoreCase));
        foreach (var i in installers)
        {
            i.Dependencies?.RemoveAll(d => string.Equals(d, app.Id, StringComparison.OrdinalIgnoreCase));
            if (i.Dependencies != null && i.Dependencies.Count == 0) i.Dependencies = null;
        }
        if (dependencies.Count > 0) app.Dependencies = dependencies;
        return app;
    }

    /// <summary>Collects Dependencies.PackageDependencies[].PackageIdentifier of the manifest root or of one installer.</summary>
    private static void AddDependencies(Dictionary<object, object> node, List<string> target)
    {
        if (node == null || !node.TryGetValue("Dependencies", out var d) || d is not Dictionary<object, object> deps) return;
        foreach (var p in L(deps, "PackageDependencies").OfType<Dictionary<object, object>>())
        {
            string id = S(p, "PackageIdentifier");
            if (id != null && !target.Contains(id, StringComparer.OrdinalIgnoreCase)) target.Add(id);
        }
    }

    private static string S(Dictionary<object, object> d, string key)
    {
        if (d == null || !d.TryGetValue(key, out var v) || v == null) return null;
        var s = v.ToString()?.Trim();
        return string.IsNullOrEmpty(s) ? null : s;
    }

    private static List<object> L(Dictionary<object, object> d, string key)
        => d != null && d.TryGetValue(key, out var v) && v is List<object> l ? l : new List<object>();

    private static string Trim(string s, int max)
    {
        if (s == null) return null;
        s = s.Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length <= max ? s : s[..(max - 1)] + "…";
    }
}

public class VersionDir
{
    public string Id;
    public string Version;
    public Dictionary<string, string> Files;
}

public class CatalogFile
{
    [JsonPropertyName("schema")] public int Schema { get; set; }
    [JsonPropertyName("generated")] public DateTime Generated { get; set; }
    [JsonPropertyName("source")] public string Source { get; set; }
    [JsonPropertyName("commit")] public string Commit { get; set; }
    [JsonPropertyName("count")] public int Count { get; set; }
    [JsonPropertyName("apps")] public List<CatalogApp> Apps { get; set; }
}

public class CatalogApp
{
    [JsonPropertyName("id")] public string Id { get; set; }
    [JsonPropertyName("n")] public string Name { get; set; }
    [JsonPropertyName("p")] public string Publisher { get; set; }
    [JsonPropertyName("v")] public string Version { get; set; }
    [JsonPropertyName("d")] public string Description { get; set; }
    [JsonPropertyName("dpt")] public string DescriptionPt { get; set; }
    [JsonPropertyName("hp")] public string Homepage { get; set; }
    [JsonPropertyName("pu")] public string PrivacyUrl { get; set; }
    [JsonPropertyName("lic")] public string License { get; set; }
    [JsonPropertyName("m")] public string Moniker { get; set; }
    [JsonPropertyName("tg")] public List<string> Tags { get; set; }
    [JsonPropertyName("dep")] public List<string> Dependencies { get; set; }
    [JsonPropertyName("i")] public List<CatalogInstaller> Installers { get; set; }
    [JsonPropertyName("x")] public CuratedEntry Extra { get; set; }
    /// <summary>The newest version in winget, when every link of it was gone and this earlier version took its place.</summary>
    [JsonPropertyName("fb")] public string FallbackFrom { get; set; }
}

public class CatalogInstaller
{
    /// <summary>Why the link no longer gives the file ("404", "410", "dns"); null when it answered or could not be judged.</summary>
    [JsonPropertyName("g")] public string Gone { get; set; }
    [JsonPropertyName("a")] public string Arch { get; set; }
    [JsonPropertyName("t")] public string Type { get; set; }
    [JsonPropertyName("nt")] public string NestedType { get; set; }
    [JsonPropertyName("s")] public string Scope { get; set; }
    [JsonPropertyName("loc")] public string Locale { get; set; }
    [JsonPropertyName("u")] public string Url { get; set; }
    [JsonPropertyName("h")] public string Sha256 { get; set; }
    [JsonPropertyName("pc")] public string ProductCode { get; set; }
    [JsonPropertyName("sw")] public string Silent { get; set; }
    [JsonPropertyName("swp")] public string SilentWithProgress { get; set; }
    [JsonPropertyName("cu")] public string Custom { get; set; }
    [JsonPropertyName("el")] public string Elevation { get; set; }
    [JsonPropertyName("ub")] public string UpgradeBehavior { get; set; }
    [JsonPropertyName("sc")] public List<long> SuccessCodes { get; set; }
    [JsonPropertyName("dep")] public List<string> Dependencies { get; set; }
    [JsonPropertyName("arp")] public List<ArpEntry> Arp { get; set; }
}

public class ArpEntry
{
    [JsonPropertyName("dn")] public string DisplayName { get; set; }
    [JsonPropertyName("dv")] public string DisplayVersion { get; set; }
    [JsonPropertyName("pub")] public string Publisher { get; set; }
    [JsonPropertyName("pc")] public string ProductCode { get; set; }
    [JsonPropertyName("uc")] public string UpgradeCode { get; set; }
}

public class CuratedFile
{
    [JsonPropertyName("apps")] public Dictionary<string, CuratedEntry> Apps { get; set; }
}

public class CuratedEntry
{
    [JsonPropertyName("processes")] public List<string> Processes { get; set; }
    [JsonPropertyName("namePattern")] public string NamePattern { get; set; }
    [JsonPropertyName("uninstallArgs")] public string UninstallArgs { get; set; }
    [JsonPropertyName("installArgs")] public string InstallArgs { get; set; }
    [JsonPropertyName("detectionFile")] public string DetectionFile { get; set; }
    [JsonPropertyName("checkVersion")] public bool? CheckVersion { get; set; }
    [JsonPropertyName("removePrevious")] public bool? RemovePrevious { get; set; }
    [JsonPropertyName("neverRemove")] public bool? NeverRemove { get; set; }
    [JsonPropertyName("notes")] public string Notes { get; set; }
    [JsonPropertyName("notesEn")] public string NotesEn { get; set; }
}
