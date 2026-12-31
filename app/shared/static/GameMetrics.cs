using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CsvHelper;
using Godot;

/// <summary>
/// Writes the metrics the core game publishes (<see cref="Core.Metrics"/>: its local player's row per turn) to
/// <c>user://metrics/&lt;GameId&gt;.csv</c>, retrying while the file is busy (clients on one machine share it).
/// </summary>
public partial class GameMetrics : Node
{
    public static GameMetrics Instance = null!;

    private const string GameMetricsLocation = "user://metrics";

    /// <summary>
    /// Rows waiting to be written, with their file path resolved when queued (during their game) — rows may still be
    /// written after the game has ended.
    /// </summary>
    private readonly IList<(MetricsRow Row, string Path)> _rowsInSaveQueue = [];
    
    /// <summary>
    /// Game whose metrics are written; set by <see cref="ClientGame"/> while it is in the scene tree.
    /// </summary>
    private GameContext? _context;

    public override void _EnterTree()
    {
        base._EnterTree();
        
        // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
        Instance ??= this;
    }

    /// <summary>Writes the rows the game's core metrics publish (its local player's, a row per turn).</summary>
    public void TrackGame(GameContext context)
    {
        if (_context is not null)
            StopTracking(_context);
        
        _context = context;
        _context.Game.Metrics.Published += OnRowPublished;
    }

    public void StopTracking(GameContext context)
    {
        if (ReferenceEquals(_context, context) is false)
            return;
        
        _context.Game.Metrics.Published -= OnRowPublished;
        _context = null;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_rowsInSaveQueue.Count == 0)
            return;

        var queued = _rowsInSaveQueue.First();
        var row = queued.Row;

        try
        {
            Write(row, queued.Path);
            _rowsInSaveQueue.Remove(queued);
        }
        catch (CsvHelperException exception)
        {
            var setAside = SetAside(queued.Path);
            Log.Error(nameof(GameMetrics), nameof(_Process),
                $"Could not read the metrics in '{queued.Path}', moved them to '{setAside}': {exception.GetType().Name}.");
        }
        catch (IOException)
        {
            if (Log.VerboseDebugEnabled)
                Log.Info(nameof(GameMetrics), nameof(_Process), 
                    $"Could not save row for player '{row.PlayerStableId}' and turn '{row.Turn}', will retry.");
        }
    }

    public override void _ExitTree()
    {
        if (_context is not null)
            StopTracking(_context);
        
        base._ExitTree();
    }

    /// <summary>
    /// Adds the row to the file, unless it has the player's turn already. The file is kept to itself from reading to
    /// writing: clients on one machine write to the same one, and would write over each other's rows otherwise.
    /// </summary>
    /// <exception cref="IOException">Another client has the file: try again.</exception>
    /// <exception cref="CsvHelperException">What is in the file can't be read.</exception>
    public static void Write(MetricsRow row, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = new FileStream(path, FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, FileShare.None);

        var isNew = file.Length == 0;
        if (isNew is false)
        {
            using var reader = new StreamReader(file, leaveOpen: true);
            using var saved = new CsvReader(reader, CultureInfo.InvariantCulture);
            if (saved.GetRecords<MetricsRow>().Any(r => r.PlayerStableId.Equals(row.PlayerStableId)
                                                        && r.Turn.Equals(row.Turn)))
                return;
        }

        file.Seek(0, SeekOrigin.End);
        using var writer = new StreamWriter(file);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
        if (isNew)
        {
            csv.WriteHeader<MetricsRow>();
            csv.NextRecord();
        }

        csv.WriteRecord(row);
        csv.NextRecord();
    }

    /// <summary>Moves a file that can't be read out of the way, so its game's metrics go on in a new one.</summary>
    /// <returns>Where it is now.</returns>
    public static string SetAside(string path)
    {
        var to = $"{path}.unreadable";
        for (var i = 2; File.Exists(to); i++)
            to = $"{path}.unreadable{i}";
        File.Move(path, to);
        return to;
    }

    private string GetFilePath()
    {
        var gameId = _context?.Session.GameId 
                     ?? throw new System.InvalidOperationException("No game is being tracked.");
        var godotPath = $"{GameMetricsLocation}/{gameId}.csv";
        var path = ProjectSettings.GlobalizePath(godotPath);
        return path;
    }

    private void OnRowPublished(MetricsRow row) => _rowsInSaveQueue.Add((row, GetFilePath()));
}
