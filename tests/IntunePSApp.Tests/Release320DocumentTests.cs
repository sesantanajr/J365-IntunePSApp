using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.2.0: the documents name the version that is released (the download buttons of the README and of the wiki are links to
/// a file of that version) and every link inside the repository leads somewhere.
/// </summary>
public class Release320DocumentTests
{
    private static readonly Regex Number = new Regex(@"\d+\.\d+\.\d+", RegexOptions.CultureInvariant);

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine(path.Prepend(Repo.Root).ToArray()));

    private static IEnumerable<string> Documents()
        => Directory.GetFiles(Repo.Root, "*.md").Concat(Directory.GetFiles(Path.Combine(Repo.Root, "docs"), "*.md", SearchOption.AllDirectories));

    private static string Short(string file) => Path.GetRelativePath(Repo.Root, file).Replace('\\', '/');

    [Fact]
    public void The_downloads_and_the_pictures_name_the_version_of_the_application()
    {
        var wrong = new List<string>();
        foreach (string file in Documents().Where(f => Path.GetFileName(f) != "CHANGELOG.md").Append(Path.Combine(Repo.Root, ".github", "RELEASE_NOTES.md")))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"(?:releases/(?:download|tag)/v|J365-IntunePSApp-)(\d+\.\d+\.\d+)"))
                if (m.Groups[1].Value != AppInfo.Version) wrong.Add(Short(file) + ": " + m.Value);
        foreach (string file in Directory.GetFiles(Path.Combine(Repo.Root, "docs", "assets"), "*.svg"))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @">[^<]*?v?(?<![\d.])(\d\.\d+\.\d+)(?![\d.])[^<]*<"))
                if (m.Groups[1].Value != AppInfo.Version) wrong.Add(Short(file) + ": " + m.Value);
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void The_notes_of_the_release_are_of_this_version()
    {
        // The release on GitHub is created with this text, and the changelog has the same version on top.
        Assert.Contains("J365 IntunePSApp " + AppInfo.Version + " ", Read(".github", "RELEASE_NOTES.md").Split('\n')[0]);
        Assert.Matches(@"^## " + Regex.Escape(AppInfo.Version) + @" - \d{4}-\d\d-\d\d\s*$", Read("CHANGELOG.md").Split('\n').First(l => l.StartsWith("## ")));
        foreach (string file in new[] { "docs/QUALITY.md", "docs/screenshots/README.md", "docs/wiki/_Footer.md" })
            Assert.Equal(AppInfo.Version, Number.Match(Read(file.Split('/'))).Value);
        Assert.Contains("J365-IntunePSApp-CatalogBuilder/" + AppInfo.Version, Read("tools", "CatalogBuilder", "Program.cs"));
    }

    [Fact]
    public void The_home_of_the_wiki_is_the_same_page_in_the_repository()
        => Assert.Equal(Read("docs", "wiki", "Home.md"), Read("docs", "wiki", "README.md"));

    [Fact]
    public void The_publication_of_the_wiki_changes_every_link_between_its_pages()
    {
        // A page of the wiki has no ".md" in its address: a link that keeps it opens the text of the file instead of the page.
        var rules = Regex.Matches(Read(".github", "workflows", "wiki.yml"), @"re\.sub\(r'((?:[^'\\]|\\.)*)'").Select(m => new Regex(m.Groups[1].Value)).ToList();
        Assert.Equal(2, rules.Count);
        var kept = new List<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(Repo.Root, "docs", "wiki"), "*.md"))
            foreach (Match link in Regex.Matches(rules.Aggregate(File.ReadAllText(file), (text, rule) => rule.Replace(text, "")), @"(?:\]\(|href="")(?!https?:)[^)""\s]*\.md[^)""\s]*"))
                kept.Add(Short(file) + ": " + link.Value);
        Assert.True(kept.Count == 0, string.Join("\n", kept));
    }

    [Fact]
    public void Every_link_of_the_documents_leads_somewhere()
    {
        const string raw = "https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/";
        const string blob = "https://github.com/sesantanajr/J365-IntunePSApp/blob/main/";
        var broken = new List<string>();
        foreach (string file in Documents())
        {
            // What is inside a code block or an `inline code` is not a link.
            string text = Regex.Replace(File.ReadAllText(file), @"(?ms)^\s*```.*?^\s*```|`[^`\n]*`", "");
            var targets = Regex.Matches(text, @"\]\(\s*<?([^)\s>]+)>?(?:\s+""[^""]*"")?\s*\)").Concat(Regex.Matches(text, @"(?:src|href)=""([^""]+)"""))
                .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).Distinct();
            foreach (string target in targets)
            {
                string folder = Path.GetDirectoryName(file), link = target;
                if (link.StartsWith(raw, StringComparison.OrdinalIgnoreCase)) { link = link[raw.Length..]; folder = Repo.Root; }
                else if (link.StartsWith(blob, StringComparison.OrdinalIgnoreCase)) { link = link[blob.Length..]; folder = Repo.Root; }
                else if (Regex.IsMatch(link, "^[a-z]+:", RegexOptions.IgnoreCase)) continue;
                var parts = link.Split('#', 2);
                string page = parts[0].Length == 0 ? file : Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(parts[0]).Replace('/', '\\')));
                if (!File.Exists(page) && !Directory.Exists(page)) broken.Add(Short(file) + ": " + target);
                else if (parts.Length == 2 && page.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !Anchors(page).Contains(Uri.UnescapeDataString(parts[1])))
                    broken.Add(Short(file) + ": " + target + " (no such heading)");
            }
        }
        Assert.True(broken.Count == 0, string.Join("\n", broken));
    }

    /// <summary>The names GitHub gives to the headings of a page, and the ones the page gives itself.</summary>
    private static HashSet<string> Anchors(string page)
    {
        string text = Regex.Replace(File.ReadAllText(page), @"(?ms)^\s*```.*?^\s*```", "");
        var names = new HashSet<string>(Regex.Matches(text, @"\b(?:id|name)=""([^""]+)""").Select(m => m.Groups[1].Value), StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(text, @"(?m)^#{1,6}\s+(.+?)\s*#*\s*$"))
        {
            string title = Regex.Replace(m.Groups[1].Value, @"<[^>]+>|\]\([^)]*\)", "");
            var name = new StringBuilder();
            foreach (char c in title.ToLowerInvariant())
                if (char.IsLetterOrDigit(c) || c is '-' or '_') name.Append(c);
                else if (c == ' ') name.Append('-');
            string unique = name.ToString();
            for (int i = 1; !names.Add(unique); i++) unique = name + "-" + i;
        }
        return names;
    }
}
