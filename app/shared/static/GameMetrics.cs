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
            if (RowIsAlreadySaved(row, queued.Path))
            {
                _rowsInSaveQueue.Remove(queued);
                return;
            }

            SaveRow(row, queued.Path);
            _rowsInSaveQueue.Remove(queued);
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

    private static bool RowIsAlreadySaved(MetricsRow row, string path)
    {
        if (File.Exists(path) is false)
            return false;

        using var stream = new StreamReader(path);
        using var csv = new CsvReader(stream, CultureInfo.InvariantCulture);
        
        var records = csv.GetRecords<MetricsRow>();
        return records.Any(r => r.PlayerStableId.Equals(row.PlayerStableId) 
                                && r.Turn.Equals(row.Turn));
    }

    private static void SaveRow(MetricsRow row, string path)
    {
        if (DirAccess.Open(GameMetricsLocation) is null)
        {
            var dir = DirAccess.Open("user://");
            dir.MakeDirRecursive(GameMetricsLocation);
        }
        
        var fileExists = File.Exists(path); 
        
        using var stream = new StreamWriter(path, append: true); 
        using var csv = new CsvWriter(stream, CultureInfo.InvariantCulture);
        
        if (fileExists is false)
        {
            csv.WriteHeader<MetricsRow>(); 
            csv.NextRecord();
        }

        csv.WriteRecord(row); 
        csv.NextRecord();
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
