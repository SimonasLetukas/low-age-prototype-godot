using System.Diagnostics;
using System.Net;
using System.Text;
using Newtonsoft.Json;

namespace LowAgeBalance;

/// <summary>
/// Writes entries of the balance log (<see cref="BalanceLog"/>) in the browser: a page served to this computer only, with
/// what changed in the content since the last entry already filled in.
/// </summary>
public sealed class LogTool(string root, string page, string version)
{
    /// <summary>How far back the last logged content is looked for.</summary>
    private const int Commits = 30;

    private readonly BalanceLog _log = new(Path.Combine(root, "docs", "balance", "log"));

    private sealed record Written(string Title, string Why, string Change);

    /// <summary>Serves the page until the program is stopped.</summary>
    public void Serve(int port, Action<string> ready)
    {
        var address = $"http://localhost:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(address);
        try
        {
            listener.Start();
        }
        catch (HttpListenerException)
        {
            throw new InvalidOperationException($"{address} is taken: is the log open already? Otherwise choose another --port.");
        }

        ready(address);
        while (listener.IsListening)
            Answer(listener.GetContext(), address);
    }

    private void Answer(HttpListenerContext context, string address)
    {
        var (request, response) = (context.Request, context.Response);
        var (status, body) = (200, "");
        try
        {
            switch (request.HttpMethod, request.Url!.AbsolutePath)
            {
                case ("GET", "/"):
                    body = page;
                    break;
                case ("GET", "/changes"):
                    body = string.Join("\n", ChangesSinceLogged().Select(line => $"- {line}"));
                    break;
                // Another page open in the browser can send things here, too, but not pretend to be this one
                case ("POST", "/save") when request.Headers["Origin"] == address.TrimEnd('/'):
                    var written = JsonConvert.DeserializeObject<Written>(new StreamReader(request.InputStream, Encoding.UTF8).ReadToEnd())!;
                    body = _log.Add(DateTime.Today, version, Data.Blueprint.ComputeHash(Content()), written.Title, written.Why, written.Change);
                    break;
                default:
                    status = 404;
                    break;
            }
        }
        catch (Exception exception)
        {
            (status, body) = (400, exception.Message);
        }

        try
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            response.StatusCode = status;
            response.ContentType = $"text/{(request.Url!.AbsolutePath == "/" ? "html" : "plain")}; charset=utf-8";
            response.ContentLength64 = bytes.Length;
            response.OutputStream.Write(bytes);
            response.Close();
        }
        catch (Exception exception) when (exception is HttpListenerException or IOException)
        {
            Console.WriteLine($"The page left before its answer: {exception.Message}");
        }
    }

    /// <summary>
    /// What changed since the newest committed content that an entry ended with, or since the last commit. The content is
    /// made from its definitions first, so none of their changes is missing.
    /// </summary>
    private IReadOnlyList<string> ChangesSinceLogged()
    {
        Run("dotnet", "run", "--project", Path.Combine(root, "data", "generator", "LowAgeDataGenerator.csproj"));
        var logged = _log.Logged;
        var last = Run("git", "log", $"-{Commits}", "--format=%h", "--", "data/data.json")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ContentAt)
            .FirstOrDefault(content => logged.Contains(Data.Blueprint.ComputeHash(content)));
        return ContentChanges.Between(last ?? ContentAt("HEAD"), Content());
    }

    private string Content() => File.ReadAllText(Path.Combine(root, "data", "data.json"));

    private string ContentAt(string commit) => Run("git", "show", $"{commit}:data/data.json");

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
