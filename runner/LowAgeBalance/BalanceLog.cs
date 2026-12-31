using System.Text.RegularExpressions;

namespace LowAgeBalance;

/// <summary>The balance log (docs/balance/log): a Markdown file for each change, named after its date and title.</summary>
public sealed class BalanceLog(string folder)
{
    /// <summary>The content some entry ended with, by its hash (the last one an entry's head names).</summary>
    public IReadOnlySet<string> Logged => Directory.GetFiles(folder, "*.md")
        .Select(path => Regex.Match(File.ReadAllText(path), @"\*\*Content:\*\*.*\b([0-9a-f]{12})\b").Groups[1].Value)
        .Where(hash => hash != "").ToHashSet();

    /// <summary>Writes an entry, and never over another one.</summary>
    /// <param name="content">The hash of the content after the change.</param>
    /// <returns>The path of its file.</returns>
    public string Add(DateTime date, string version, string content, string title, string why, string change)
    {
        var slug = Regex.Replace(Regex.Replace(title.ToLowerInvariant(), "['’]", ""), "[^a-z0-9]+", "-").Trim('-');
        if (slug == "")
            throw new InvalidOperationException("The entry needs a title.");
        var path = Path.Combine(folder, $"{date:yyyy-MM-dd}-{slug}.md");
        if (File.Exists(path))
            throw new InvalidOperationException($"There is an entry {Path.GetFileName(path)} already.");
        File.WriteAllText(path, $"""
            # {title.Trim()}

            **Date:** {date:yyyy-MM-dd} · **Game version:** {version} · **Content:** {content}

            **Why:** {why.Trim()}

            **Change:**

            {change.Trim()}

            """.ReplaceLineEndings("\n"));
        return path;
    }
}
