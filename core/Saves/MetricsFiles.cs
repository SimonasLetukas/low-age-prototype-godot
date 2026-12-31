using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace LowAgeCore;

/// <summary>
/// The metrics of games in a folder, as CSV: for each game its players' rows (<c>&lt;GameId&gt;.csv</c>) and what
/// happened to them (<c>&lt;GameId&gt;.happenings.csv</c>). Everyone who plays games writes them here in the same way,
/// the game's clients as well as the headless runner, and whoever wants to know about games reads them.
/// </summary>
public sealed class MetricsFiles(string folder)
{
    private const string Happenings = ".happenings";

    /// <summary>The games there are metrics of.</summary>
    public IReadOnlyList<Guid> Games => Directory.Exists(folder) is false ? [] : Directory.GetFiles(folder, "*.csv")
        .Select(path => Guid.TryParse(Path.GetFileNameWithoutExtension(path), out var game) ? game : (Guid?)null).OfType<Guid>().ToList();

    public IReadOnlyList<MetricsRow> RowsOf(Guid game) => Read<MetricsRow>(PathOf(game, ""));

    public IReadOnlyList<MetricsHappening> HappeningsOf(Guid game) => Read<MetricsHappening>(PathOf(game, Happenings));

    /// <summary>
    /// Adds a player's turn, once: it is there already when a game is loaded again, as its past is played again then, or
    /// when another client on this machine wrote it.
    /// </summary>
    /// <returns>Where the file was moved to that couldn't be read, if so: the game goes on in a new one.</returns>
    /// <exception cref="IOException">Somebody else is writing (clients on one machine share the file): try again.</exception>
    public string? Add(Guid game, MetricsRow row) => Add(PathOf(game, ""), [row], isFromBefore: known => known.GameVersion == "");

    /// <inheritdoc cref="Add(Guid,MetricsRow)"/>
    /// <param name="happenings">All of one player and turn.</param>
    public string? Add(Guid game, IReadOnlyList<MetricsHappening> happenings) => Add(PathOf(game, Happenings), happenings);

    private string PathOf(Guid game, string kind) => Path.Combine(folder, $"{game}{kind}.csv");

    /// <param name="isFromBefore">Whether a record tells less than a new one would, which then takes its place.</param>
    private string? Add<T>(string path, IReadOnlyList<T> records, Func<T, bool>? isFromBefore = null) where T : IMetricsRecord
    {
        if (records.Count == 0)
            return null;

        Directory.CreateDirectory(folder);
        try
        {
            AddTo(path, records, isFromBefore);
            return null;
        }
        catch (FormatException)
        {
            var aside = SetAside(path);
            AddTo(path, records, isFromBefore);
            return aside;
        }
    }

    /// <summary>
    /// The file is kept to itself from reading to writing: clients on one machine would write over each other's rows
    /// otherwise.
    /// </summary>
    private static void AddTo<T>(string path, IReadOnlyList<T> records, Func<T, bool>? isFromBefore) where T : IMetricsRecord
    {
        using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var reader = new StreamReader(file, leaveOpen: true);
        var text = reader.ReadToEnd();
        var written = Parse<T>(text);

        bool IsOfTheSameTurn(T record) => record.PlayerStableId == records[0].PlayerStableId && record.Turn == records[0].Turn;
        if (written.Any(record => IsOfTheSameTurn(record) && isFromBefore?.Invoke(record) is not true))
            return;

        var kept = written.Where(record => IsOfTheSameTurn(record) is false).ToList();
        // A file from before there were as many columns is written anew with all of them
        var goesOn = kept.Count == written.Count && text.StartsWith($"{HeaderOf<T>()}\n");
        if (goesOn is false)
            file.SetLength(0);
        file.Seek(0, SeekOrigin.End);
        using var writer = new StreamWriter(file);
        writer.Write(goesOn ? TextOf(records) : $"{HeaderOf<T>()}\n{TextOf(kept)}{TextOf(records)}");
    }

    private static string SetAside(string path)
    {
        var to = $"{path}.unreadable";
        for (var i = 2; File.Exists(to); i++)
            to = $"{path}.unreadable{i}";
        File.Move(path, to);
        return to;
    }

    private static IReadOnlyList<T> Read<T>(string path) => File.Exists(path) ? Parse<T>(File.ReadAllText(path)) : [];

    #region CSV

    private static IReadOnlyList<PropertyInfo> ColumnsOf<T>() => typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .OrderBy(property => property.MetadataToken).ToList();

    private static string HeaderOf<T>() => string.Join(",", ColumnsOf<T>().Select(column => column.Name));

    private static string TextOf<T>(IEnumerable<T> records)
    {
        var columns = ColumnsOf<T>();
        return string.Concat(records.Select(record => string.Join(",", columns.Select(column => Cell(column.GetValue(record)))) + "\n"));
    }

    private static string Cell(object? value)
    {
        var text = value switch
        {
            DateTimeOffset time => time.ToString("O", CultureInfo.InvariantCulture),
            IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
            _ => value?.ToString() ?? ""
        };
        return text.IndexOfAny([',', '"', '\n', '\r']) < 0 ? text : $"\"{text.Replace("\"", "\"\"")}\"";
    }

    /// <summary>The records of a CSV; what is no column of them any more is passed over, what is missing keeps its default.</summary>
    /// <exception cref="FormatException">It is no such CSV.</exception>
    public static IReadOnlyList<T> Parse<T>(string csv)
    {
        var lines = Lines(csv).ToList();
        if (lines.Count == 0)
            return [];

        var columns = lines[0].Select(name => typeof(T).GetProperty(name)).ToList();
        if (columns[0] is null)
            throw new FormatException("A CSV of metrics starts with the names of its columns.");

        return lines.Skip(1).Select(cells =>
        {
            // Not through a constructor, which would ask for what is required
            var record = (T)Activator.CreateInstance(typeof(T))!;
            foreach (var (column, cell) in columns.Zip(cells))
                column?.SetValue(record, ValueOf(cell, column.PropertyType));
            return record;
        }).ToList();
    }

    private static object ValueOf(string cell, Type type) => type switch
    {
        _ when type.IsEnum => Enum.TryParse(type, cell, out var value) ? value! : throw new FormatException($"'{cell}' is no {type.Name}."),
        _ when type == typeof(Guid) => Guid.Parse(cell),
        _ when type == typeof(DateTimeOffset) => DateTimeOffset.Parse(cell, CultureInfo.InvariantCulture),
        _ => Convert.ChangeType(cell, type, CultureInfo.InvariantCulture)
    };

    private static IEnumerable<List<string>> Lines(string csv)
    {
        var (cells, cell, isQuoted) = (new List<string>(), new StringBuilder(), false);
        for (var i = 0; i < csv.Length; i++)
        {
            var character = csv[i];
            if (isQuoted && character == '"' && i + 1 < csv.Length && csv[i + 1] == '"')
                cell.Append(csv[++i]);
            else if (character == '"')
                isQuoted = isQuoted is false;
            else if (isQuoted is false && character is ',' or '\n')
            {
                cells.Add(cell.ToString().TrimEnd('\r'));
                cell.Clear();
                if (character == ',')
                    continue;
                yield return cells;
                cells = [];
            }
            else
                cell.Append(character);
        }

        if (cells.Count == 0 && cell.Length == 0)
            yield break;
        cells.Add(cell.ToString());
        yield return cells;
    }

    #endregion
}
