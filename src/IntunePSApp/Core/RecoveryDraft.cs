using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// The package open in the editor, kept aside while it has changes that exist nowhere else: a sign-out, a power cut or a
    /// failure of the application does not take them, and the next start offers them again. A draft is a project file like
    /// any other, in the "recovery" folder of the application data, one per session.
    /// </summary>
    public sealed class RecoveryDraft
    {
        private const string ProjectKey = "RecoveryProject";

        public string File { get; private init; }
        public PackageSettings Settings { get; private init; }
        /// <summary>The project it was opened from or saved to; empty when it never had one.</summary>
        public string Project { get; private init; }
        public DateTime Kept { get; private init; }
        /// <summary>When that project was last saved; null when it is not there any more.</summary>
        public DateTime? ProjectSaved { get; private init; }

        /// <summary>
        /// The project was saved after the draft was kept (it was left for later, and the project opened meanwhile): the draft
        /// is the older of the two, and must not be saved over it without anybody noticing.
        /// </summary>
        public bool IsOlderThanProject => ProjectSaved > Kept;

        public static string Folder => Path.Combine(AppPaths.Data, "recovery");

        public static string NewFile() => Path.Combine(Folder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.json");

        public static void Save(string file, PackageSettings s, string project)
        {
            var json = JsonSerializer.SerializeToNode(s, Json.Options).AsObject();
            json[ProjectKey] = project ?? "";
            Json.Save(file, json);
        }

        public static void Remove(string file)
        {
            if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
        }

        /// <summary>The drafts of the sessions that ended without saving, the most recent first.</summary>
        public static List<RecoveryDraft> All()
        {
            var list = new List<RecoveryDraft>();
            if (!Directory.Exists(Folder)) return list;
            foreach (string file in Directory.GetFiles(Folder, "*.json"))
            {
                try
                {
                    string project = JsonNode.Parse(Json.ReadShared(file))?[ProjectKey]?.GetValue<string>() ?? "";
                    list.Add(new RecoveryDraft
                    {
                        File = file,
                        Settings = PackageBuilder.LoadProject(file),
                        Project = project,
                        Kept = System.IO.File.GetLastWriteTime(file),
                        ProjectSaved = System.IO.File.Exists(project) ? System.IO.File.GetLastWriteTime(project) : null
                    });
                }
                catch (Exception ex) { Log.Warn(T("Log_FileReadFailed", Path.GetFileName(file), ex.Message)); }
            }
            return list.OrderByDescending(d => d.Kept).ToList();
        }

        /// <summary>True for the changes of this project, however its path was written.</summary>
        public bool IsOf(string project)
        {
            try { return Project.Length > 0 && string.Equals(Path.GetFullPath(Project), Path.GetFullPath(project), StringComparison.OrdinalIgnoreCase); }
            catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException) { return false; }
        }
    }
}
