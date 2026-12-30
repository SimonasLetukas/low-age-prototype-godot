using LowAgeCommon;
using Newtonsoft.Json;

namespace MultipurposePathfinding;

public class Point : IEquatable<Point>
{
    public required int Id { get; init; }
    public required Vector2Int Position { get; init; }
    public required int HighGroundAscensionLevel { get; init; }
    public required bool IsHighGround { get; init; }
    /// <summary>
    /// A high ground point an ascendable connects to the low ground: those connections cost no climbing.
    /// </summary>
    [JsonIgnore]
    public bool ConnectedToLowGround
    {
        get => States?[Id].ConnectedToLowGround ?? _own.ConnectedToLowGround;
        internal set => Own().ConnectedToLowGround = value;
    }

    public bool IsLowGround => IsHighGround is false;
    public bool IsAscendable => HighGroundAscensionLevel != Configuration.MaxAscensionLevel;
    public float Weight => Configuration.TerrainWeights[CalculatedTerrainIndex];
        
    // Travels as set, not as read: read back, a terrain's infinite weight would become the impassable index
    [JsonProperty(nameof(IsImpassable), Order = -2)] // first, as it always was in saves
    private bool IsSetImpassable
    {
        get => States?[Id].IsSetImpassable ?? _own.IsSetImpassable;
        set => Own().IsSetImpassable = value;
    }

    /// <summary>
    /// Whether nothing can pass the point: it was set impassable (e.g. occupied) or its terrain has an infinite weight.
    /// </summary>
    [JsonIgnore]
    public bool IsImpassable
    {
        get
        {
            if (IsSetImpassable)
                return true;
            var weight = Configuration.TerrainWeights[CalculatedTerrainIndex];
            return weight.Equals(float.PositiveInfinity);
        }
        set => IsSetImpassable = value;
    }

    [JsonProperty] // Points travel in game events (e.g. a targeted tile)
    public int OriginalTerrainIndex
    {
        get => States?[Id].OriginalTerrainIndex ?? _own.OriginalTerrainIndex;
        internal set => Own().OriginalTerrainIndex = value;
    }
        
    public int CalculatedTerrainIndex => IsSetImpassable
        ? Configuration.ImpassableIndex
        : UnoccupiedTerrainIndex;

    /// <summary>The terrain index the point has when nothing set it impassable.</summary>
    internal int UnoccupiedTerrainIndex => IsHighGround
        ? Configuration.HighGroundIndex
        : OriginalTerrainIndex;

    [JsonProperty] // TODO not serializing this would reduce the amount of text logged by ~50%, perhaps static class could be used instead?
    internal Configuration Configuration { get; init; } = null!;

    /// <summary>
    /// The states of the graph the point is of, which it tells and changes; null for a point of no graph (e.g. read from
    /// a game event), which has its own.
    /// </summary>
    [JsonIgnore]
    internal PointStates? States { get; init; }

    private PointState _own;

    private ref PointState Own()
    {
        if (States is not null)
            return ref States.Own(Id);

        return ref _own;
    }
        
    public bool Equals(Point? other)
    {
        return other is not null
               && Id == other.Id
               && Position.Equals(other.Position)
               && IsHighGround == other.IsHighGround;
    }

    public override bool Equals(object? obj)
    {
        return obj is Point other && Equals(other);
    }

    public override int GetHashCode()
    {
        unchecked
        {
            var hashCode = Id;
            hashCode = (hashCode * 397) ^ Position.GetHashCode();
            hashCode = (hashCode * 397) ^ IsHighGround.GetHashCode();
            return hashCode;
        }
    }

    public override string ToString()
    {
        var level = IsHighGround ? "High" : "Low";
        var connected = ConnectedToLowGround ? " connected to low ground" : string.Empty;
        return $"{level} point {Position}{connected}";
    }
}