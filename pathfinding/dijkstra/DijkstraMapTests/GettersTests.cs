using FluentAssertions;
using DijkstraMap;
using DijkstraMap.Methods;

namespace DijkstraMapTests;

public class GettersTests
{
    private readonly Dijkstra _dijkstraMap = new();

    [Fact]
    public void GetAvailableId_ShouldGetTheSmallestUnusedPointId()
    {
        var id = _dijkstraMap.GetAvailableId();
        id.Should().BeEquivalentTo(new PointId(0));
        
        id = _dijkstraMap.GetAvailableId();
        id.Should().BeEquivalentTo(new PointId(0));
        
        for (var i = 0; i < 100; i++)
        {
            id = _dijkstraMap.GetAvailableId();
            id.Should().BeEquivalentTo(new PointId(i));
            _dijkstraMap.AddPoint(id, Terrain.Default);
        }
    }
    
    [Fact]
    public void GetAvailableId_ShouldGetTheSmallestUnusedPointIdAboveThreshold()
    {
        var id = _dijkstraMap.GetAvailableId(new PointId(4));
        id.Should().BeEquivalentTo(new PointId(4));
    }
    
    [Fact]
    public void GetAvailableId_ShouldGetTheSmallestUnusedPointIdAboveThreshold_WhenPointAlreadyExists()
    {
        _dijkstraMap.AddPoint(new PointId(4), Terrain.Default);
        var id = _dijkstraMap.GetAvailableId(new PointId(4));
        id.Should().BeEquivalentTo(new PointId(5));
    }

    [Fact]
    public void GetShortestPathFromPoint()
    {
        for (var i = 0; i < 5; i++)
        {
            _dijkstraMap.AddPoint(new PointId(i), Terrain.Default);
        }

        for (var i = 0; i < 4; i++)
        {
            _dijkstraMap.ConnectPoints(new PointId(i + 1), new PointId(i), null, false);
        }
        
        _dijkstraMap.Recalculate(0);
        using var pathIterator = _dijkstraMap.GetShortestPathFromPoint(new PointId(3)).GetEnumerator();
        
        pathIterator.MoveNext().Should().BeTrue();
        pathIterator.Current.Should().BeEquivalentTo(new PointId(2));
        
        pathIterator.MoveNext().Should().BeTrue();
        pathIterator.Current.Should().BeEquivalentTo(new PointId(1));
        
        pathIterator.MoveNext().Should().BeTrue();
        pathIterator.Current.Should().BeEquivalentTo(new PointId(0));
        
        pathIterator.MoveNext().Should().BeFalse();
    }

    [Fact]
    public void GetStepsFrom_ShouldCostWhatRecalculateAddsUp_LeavingOutDisabledPoints()
    {
        // 0(t:1) -[w:1]- 1(t:2) -[w:3]- 2(t:1)
        //                \[w:1]- 3(t:1, disabled)
        _dijkstraMap.AddPoint(0, new Terrain(1));
        _dijkstraMap.AddPoint(1, new Terrain(2));
        _dijkstraMap.AddPoint(2, new Terrain(1));
        _dijkstraMap.AddPoint(3, new Terrain(1));
        _dijkstraMap.ConnectPoints(0, 1);
        _dijkstraMap.ConnectPoints(1, 2, 3f);
        _dijkstraMap.ConnectPoints(1, 3);
        _dijkstraMap.DisablePoint(3);
        var terrainWeights = new Dictionary<int, float> { { 1, 1f }, { 2, 2f } };

        _dijkstraMap.Recalculate(0, inputIsDestination: false, terrainWeights: terrainWeights);
        var fromOrigin = _dijkstraMap.GetStepsFrom(0, terrainWeights).Single();
        var fromNext = _dijkstraMap.GetStepsFrom(1, terrainWeights).Where(step => step.To.Value != 0).ToList();

        fromOrigin.To.Should().Be(new PointId(1));
        fromOrigin.Cost.Should().Be(_dijkstraMap.GetCostAtPoint(1));
        fromNext.Should().ContainSingle().Which.To.Should().Be(new PointId(2));
        new Cost(fromOrigin.Cost.Value + fromNext.Single().Cost.Value).Should().Be(_dijkstraMap.GetCostAtPoint(2));
    }
}