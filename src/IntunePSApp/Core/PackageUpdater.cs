using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Updates packages already made. Each new package starts from the project of the earlier one, so its messages, actions,
    /// branding, detection and uninstall stay as they were left, and takes the installer of the newest version in the
    /// database. <see cref="BatchPackager.RunAsync"/> runs them; a new version that is not like the earlier one (another
    /// format, another name in Windows, for another kind of user) is skipped with the reason and opens in the editor.
    /// </summary>
    public static class PackageUpdater
    {
        /// <summary>One item for each package with a newer version in the database.</summary>
        public static List<BatchItem> Plan(IEnumerable<PackageHistoryItem> packages, AppConfig cfg)
        {
            var items = new List<BatchItem>();
            foreach (var p in (packages ?? Enumerable.Empty<PackageHistoryItem>()).Where(p => p?.HasUpdate == true))
                if (CatalogService.Instance.ById(p.CatalogId) is CatalogApp app)
                    items.Add(new BatchItem(app, PickInstaller(app, p.Architecture, p.InstallerType, p.InstallBehavior, cfg), p));
            return items;
        }

        /// <summary>The packages of these applications (ids of the database, or "all"). <paramref name="unknown"/>: the ids no package has.</summary>
        public static List<PackageHistoryItem> Select(IReadOnlyList<PackageHistoryItem> packages, IReadOnlyList<string> ids, out List<string> unknown)
        {
            unknown = new List<string>();
            if (ids.Any(i => string.Equals(i, "all", StringComparison.OrdinalIgnoreCase))) return packages.ToList();
            unknown.AddRange(ids.Where(id => !packages.Any(p => string.Equals(p.CatalogId, id, StringComparison.OrdinalIgnoreCase))));
            return packages.Where(p => ids.Contains(p.CatalogId, StringComparer.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>The packages with a newer version, as JSON (--update-packages --check).</summary>
        public static string List(IEnumerable<PackageHistoryItem> packages)
            => JsonSerializer.Serialize(packages.Where(p => p.HasUpdate).Select(p => new
            {
                Id = p.CatalogId, Name = p.AppName, Version = p.PackagedVersion, p.LatestVersion, p.Architecture, p.Folder, Published = p.IsPublished
            }).ToList(), Json.Options);

        /// <summary>The installer of a new version for a package of this architecture, format (MSI or EXE) and user (System or User).</summary>
        public static CatalogInstaller PickInstaller(CatalogApp app, string architecture, string type, string behavior, AppConfig cfg)
            => CatalogService.PickInstaller(app, string.IsNullOrEmpty(architecture) ? cfg?.PreferredArch : architecture, cfg?.PreferredLocale,
                type == "MSI" ? true : type == "EXE" ? false : null, forUser: behavior == "User");

        /// <summary>The project of the earlier package with the new installer, to be built beside it.</summary>
        public static PackageSettings Settings(PackageHistoryItem earlier, InstallerInfo info, AppConfig cfg)
        {
            var s = PackageBuilder.LoadProject(earlier.ProjectFile);
            InstallerAnalyzer.ApplyNewVersion(s, info);
            // Where the packages are now, whatever the project says: they may have been moved. Built anywhere else, the list
            // would go on offering the same update.
            string home = Path.GetDirectoryName(Path.GetFullPath(earlier.Folder));
            bool usual = !string.IsNullOrWhiteSpace(cfg?.OutputFolder) && string.Equals(home, Path.TrimEndingDirectorySeparator(Path.GetFullPath(cfg.OutputFolder)), StringComparison.OrdinalIgnoreCase);
            s.OutputRoot = usual ? "" : home;
            return s;
        }

        /// <summary>
        /// Why the new version is not packaged without someone looking at it. What the earlier package already had (no silent
        /// switches, a name other applications share) was decided when it was made.
        /// </summary>
        public static List<string> Blockers(PackageHistoryItem earlier, PackageSettings s, ValidationResult v, InstallerInfo info, CatalogInstaller installer)
        {
            var list = new List<string>(v?.Errors ?? new List<string>());
            if (!string.IsNullOrEmpty(earlier.InstallerType) && !string.Equals(earlier.InstallerType, info.Type, StringComparison.OrdinalIgnoreCase))
                list.Add(T("PkgUpdate_OtherFormat", info.Type, earlier.InstallerType));

            bool forUser = s.InstallBehavior == "User";
            bool told = Regex.IsMatch(s.InstallArgs ?? "", @"ALLUSERS|CURRENTUSER|PER-?MACHINE|PER-?USER|SCOPE=", RegexOptions.IgnoreCase);
            if (!told && !forUser && installer?.Scope == "user") list.Add(T("PkgUpdate_OnlyForUser"));
            else if (!told && forUser && installer?.Scope == "machine") list.Add(T("PkgUpdate_OnlyForMachine"));

            // The names under which Windows will list it, when they are known: from the manifest, or from the MSI itself.
            var names = (installer?.Arp ?? new List<ArpEntry>()).Select(e => e.DisplayName).Append(info.Type == "MSI" ? info.MsiProductName : null)
                .Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            string pattern = s.DetectionMethod is "Registry" or "RegistryAndFile" ? s.DetectionNamePattern : null;
            // Someone wrote the number of the earlier version ("QGIS 3.44*"): only they know whether the new one replaces it.
            if (new[] { s.UninstallPattern, pattern }.FirstOrDefault(p => Names.PatternIsOfVersion(p, earlier.AppVersion, s.AppVersion)) is string old) list.Add(T("PkgUpdate_OldName", old.Trim()));
            else if (names.Count > 0 && !string.IsNullOrWhiteSpace(pattern) && !names.Any(InstallerAnalyzer.WildcardToRegex(pattern.Trim()).IsMatch))
                list.Add(T("PkgUpdate_OtherName", names[0], pattern.Trim()));
            // A name that had to follow the new version is wider than the one that was accepted.
            if (info.ReplacedPattern != null && BatchPackager.SharedName(s, CatalogService.Instance.ById(s.CatalogId)) is string shared) list.Add(shared);
            return list;
        }

        /// <summary>Notes about an update that was built, for the person who publishes it.</summary>
        public static List<string> Notes(BatchItem item, PackageSettings s, ValidationResult v, InstallerInfo info)
        {
            var notes = (v?.Warnings ?? new List<string>()).ToList();
            if (info.ReplacedPattern != null) notes.Add(T("Analysis_PatternReplaced", info.ReplacedPattern, info.UninstallPattern));
            var kept = Words(s.InstallArgs);
            if (info.Type == "EXE" && Words(info.InstallArgs).Any(w => !kept.Contains(w, StringComparer.OrdinalIgnoreCase)))
                notes.Add(T("PkgUpdate_OtherSwitches", info.InstallArgs.Trim(), (s.InstallArgs ?? "").Trim()));
            var deps = CatalogService.Instance.DependenciesOf(item.App, item.Installer);
            if (deps.Count > 0) notes.Add(T("Batch_Dependencies", string.Join(", ", deps.Select(d => d.Title))));
            return notes;
        }

        private static string[] Words(string text) => (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        /// The publication of the update of a package: the very app the earlier one was published as, whatever its name in
        /// Intune is now. Null when that was in another tenant: a package of one customer is never sent to another because
        /// this computer is connected to it now.
        /// </summary>
        public static PublishOptions Publication(PackageHistoryItem earlier, PublishOptions o)
        {
            if (earlier?.IsPublished != true) return o;
            string there = (earlier.Publication.TenantId ?? "").Trim();
            var here = new[] { IntuneConnection.TenantId, IntuneConnection.SessionTenant }.Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (here.Contains(there, StringComparer.OrdinalIgnoreCase))
            {
                if (o.IfExists is "Update" or "Supersede") o.AppId = earlier.Publication.AppId;
                return o;
            }
            // An id and a domain cannot be compared: the app is looked up by its name.
            return there.Length > 0 && here.Any(t => IntunePublisher.IsGuid(t) == IntunePublisher.IsGuid(there)) ? null : o;
        }

        /// <summary>Publishes to the app published before; when it was deleted from Intune since, by the name of the app.</summary>
        internal static async Task<PublishResult> PublishAsync(PublishOptions o, Func<PublishOptions, Task<PublishResult>> run)
        {
            var r = await run(o);
            if (string.IsNullOrEmpty(o.AppId) || !IntunePublisher.AppIsGone(r)) return r;
            o.AppId = "";
            return await run(o);
        }
    }
}
