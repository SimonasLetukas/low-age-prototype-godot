namespace LowAgeTests.Core;

/// <summary>
/// Records what the core map asks its view to show.
/// </summary>
internal class FakeMapView : IMapView
{
    public List<string> Log { get; } = [];
    public void HideVision(IList<LowAgeCore.Tile> hidden) => Log.Add($"hidden {hidden.Count}");
    public void ShowVision(Player player, IList<LowAgeCore.Tile> revealed) => Log.Add("vision");
    public void HideOccupation(LowAgeCore.Entity entity, IList<LowAgeCore.Tile> left) => Log.Add($"left {left.Count}");
    public void ShowMove(LowAgeCore.Unit unit, IList<LowAgeCore.Tile> path) => Log.Add($"moved {path.Count}");
    public void ShowCandidate(LowAgeCore.Entity entity) => Log.Add("candidate");
    public void ShowDroppedToLowGround(LowAgeCore.Entity entity) => Log.Add("dropped");
    public void ShowOccupation(LowAgeCore.Entity entity, IList<LowAgeCore.Tile> occupied) 
        => Log.Add($"occupied {occupied.Count}");
}
