using System.Diagnostics;
using System.Text;

namespace LowAgeBalance;

/// <summary>The content (data/data.json) as it is, and as it was in any commit.</summary>
/// <param name="others">Contents that were never committed, but something was played with.</param>
public sealed class ContentHistory(string root, IReadOnlyList<string>? others = null)
{
    public string Current => File.ReadAllText(Path.Combine(root, "data", "data.json"));

    /// <summary>The content a commit left, by the commit.</summary>
    public string At(string commit) => Run("git", "show", $"{commit}:data/data.json");

    /// <summary>The contents committed, the newest first.</summary>
    public IEnumerable<string> Committed => Run("git", "log", "--all", "--date-order", "--format=%h", "--", "data/data.json")
        .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(At);

    /// <summary>The content with the hash, if it is the current one, a given one or was ever committed.</summary>
    public string? Find(string hash) => (others ?? []).Prepend(Current).Concat(Committed).FirstOrDefault(content => Data.Blueprint.ComputeHash(content) == hash);

    /// <summary>Makes the content from its definitions anew.</summary>
    public void Regenerate() => Run("dotnet", "run", "--project", Path.Combine(root, "data", "generator", "LowAgeDataGenerator.csproj"));

    private string Run(string program, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false)
        })!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new InvalidOperationException($"{program} {arguments[0]}: {error.Result}{output}");
    }
}
