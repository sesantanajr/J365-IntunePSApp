using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using J365.IntunePSApp.Localization;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Discovers and exports the bundled Enterprise Starter Kits (.j365batch.json) and the
    /// 20+ Microsoft Intune Endpoint Analytics Proactive Remediations library (Detect + Remediate pairs).
    /// </summary>
    public static class RemediationsService
    {
        public sealed class RemediationItem
        {
            [JsonPropertyName("id")] public string Id { get; set; } = "";
            [JsonPropertyName("category")] public string Category { get; set; } = "";
            [JsonPropertyName("nameEn")] public string NameEn { get; set; } = "";
            [JsonPropertyName("namePt")] public string NamePt { get; set; } = "";
            [JsonPropertyName("descriptionEn")] public string DescriptionEn { get; set; } = "";
            [JsonPropertyName("descriptionPt")] public string DescriptionPt { get; set; } = "";
            [JsonPropertyName("runAs")] public string RunAs { get; set; } = "System";
            [JsonPropertyName("runIn64Bit")] public bool RunIn64Bit { get; set; } = true;
            [JsonPropertyName("detectScript")] public string DetectScript { get; set; } = "";
            [JsonPropertyName("remediateScript")] public string RemediateScript { get; set; } = "";

            [JsonIgnore] public string Folder { get; set; } = "";
            [JsonIgnore] public string DisplayName => Loc.Instance.IsPortuguese && !string.IsNullOrWhiteSpace(NamePt) ? NamePt : NameEn;
            [JsonIgnore] public string DisplayDescription => Loc.Instance.IsPortuguese && !string.IsNullOrWhiteSpace(DescriptionPt) ? DescriptionPt : DescriptionEn;
            [JsonIgnore] public string DetectPath => string.IsNullOrEmpty(Folder) ? "" : Path.Combine(Folder, DetectScript);
            [JsonIgnore] public string RemediatePath => string.IsNullOrEmpty(Folder) ? "" : Path.Combine(Folder, RemediateScript);
        }

        public sealed class StarterKitInfo
        {
            public string FilePath { get; init; } = "";
            public BatchManifest Manifest { get; init; } = new BatchManifest();
            public string Name => string.IsNullOrWhiteSpace(Manifest.Name) ? Path.GetFileNameWithoutExtension(FilePath) : Manifest.Name;
            public string Description => Manifest.Description ?? "";
            public int AppCount => Manifest.Apps?.Count ?? 0;
        }

        private sealed class ManifestDoc
        {
            [JsonPropertyName("remediations")] public List<RemediationItem> Remediations { get; set; } = new List<RemediationItem>();
        }

        public static string ResolveRemediationsDir()
        {
            if (Directory.Exists(AppPaths.BundledRemediationsDir)) return AppPaths.BundledRemediationsDir;
            // Dev / repo fallback when running directly from source tree.
            var dir = new DirectoryInfo(AppPaths.ExeDir);
            for (int i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
            {
                string cand = Path.Combine(dir.FullName, "assets", "remediations");
                if (Directory.Exists(cand)) return cand;
            }
            return AppPaths.BundledRemediationsDir;
        }

        public static string ResolveKitsDir()
        {
            if (Directory.Exists(AppPaths.BundledKitsDir)) return AppPaths.BundledKitsDir;
            var dir = new DirectoryInfo(AppPaths.ExeDir);
            for (int i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
            {
                string cand = Path.Combine(dir.FullName, "assets", "kits");
                if (Directory.Exists(cand)) return cand;
            }
            return AppPaths.BundledKitsDir;
        }

        public static List<RemediationItem> LoadRemediations(string directory = null)
        {
            string dir = directory ?? ResolveRemediationsDir();
            string manifestPath = Path.Combine(dir, "manifest.json");
            if (!File.Exists(manifestPath)) return new List<RemediationItem>();
            try
            {
                var doc = JsonSerializer.Deserialize<ManifestDoc>(File.ReadAllText(manifestPath, Encoding.UTF8), Json.Options);
                var list = doc?.Remediations ?? new List<RemediationItem>();
                foreach (var item in list) item.Folder = dir;
                return list;
            }
            catch { return new List<RemediationItem>(); }
        }

        public static List<StarterKitInfo> LoadStarterKits(string directory = null)
        {
            string dir = directory ?? ResolveKitsDir();
            if (!Directory.Exists(dir)) return new List<StarterKitInfo>();
            var list = new List<StarterKitInfo>();
            foreach (var f in Directory.GetFiles(dir, "*.j365batch.json", SearchOption.TopDirectoryOnly).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var m = BatchPackager.LoadManifest(f);
                    list.Add(new StarterKitInfo { FilePath = f, Manifest = m });
                }
                catch { }
            }
            return list;
        }

        /// <summary>Exports a remediation's Detect.ps1, Remediate.ps1 and an Intune import guide to <paramref name="destFolder"/>.</summary>
        public static string ExportRemediation(RemediationItem item, string destFolder)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            string targetDir = Path.Combine(destFolder, Names.Safe(item.Id));
            Directory.CreateDirectory(targetDir);
            if (File.Exists(item.DetectPath)) File.Copy(item.DetectPath, Path.Combine(targetDir, Path.GetFileName(item.DetectPath)), true);
            if (File.Exists(item.RemediatePath)) File.Copy(item.RemediatePath, Path.Combine(targetDir, Path.GetFileName(item.RemediatePath)), true);

            var sb = new StringBuilder();
            sb.AppendLine($"J365 IntunePSApp - Intune Proactive Remediation Pack");
            sb.AppendLine($"====================================================");
            sb.AppendLine($"Name        : {item.NameEn} / {item.NamePt}");
            sb.AppendLine($"Category    : {item.Category}");
            sb.AppendLine($"Run as      : {item.RunAs}");
            sb.AppendLine($"64-bit PS   : {(item.RunIn64Bit ? "Yes" : "No")}");
            sb.AppendLine($"Detect      : {Path.GetFileName(item.DetectPath)}");
            sb.AppendLine($"Remediate   : {Path.GetFileName(item.RemediatePath)}");
            sb.AppendLine();
            sb.AppendLine("Intune Admin Center -> Devices -> Scripts and remediations -> Remediations -> Create.");
            File.WriteAllText(Path.Combine(targetDir, "README-Intune.txt"), sb.ToString(), TextFiles.Utf8NoBom);
            return targetDir;
        }
    }
}
