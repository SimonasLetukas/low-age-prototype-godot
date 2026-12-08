using AutoFixture;
using AutoFixture.AutoMoq;
using FluentAssertions;
using LowAgeCommon;
using LowAgeData.Domain.Entities.Actors.Structures;
using LowAgeTests.Helpers;
using Area = LowAgeCommon.Area;
using Array = System.Array;

namespace LowAgeTests.Core;

public class StructureFootprintTests
{
    private static StructureFootprint Create(Vector2Int size, Vector2Int centerPoint, IEnumerable<Area> walkableAreas)
        => new(new Fixture()
            .Customize(new AutoMoqCustomization { ConfigureMembers = true })
            .For<Structure>()
            .With(x => x.Size, size)
            .With(x => x.CenterPoint, centerPoint)
            .With(x => x.WalkableAreas, walkableAreas.ToList())
            .Create());

    public static IEnumerable<object[]> GetExpectedRotationResultsByInitialStructureConfiguration()
    { 
/*           x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2
            y           y           y           y
            -1          -1          -1          -1
            0     o     0     o     0     o     0     o
            1           1           1           1
            2           2           2           2
            |			|           |           |
  rotation: | bot-right | bot-left  | top-left  | top-right
x size:		| 1,1	    | 1,1	    | 1,1       | 1,1
o center:   | 0,0		| 0,0       | 0,0       | 0,0 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(1, 1), new Vector2Int(0, 0), Array.Empty<Area>()),
            
            // Expected after 1 rotation:
            (new Vector2Int(1, 1), new Vector2Int(0, 0), Array.Empty<Area>()),
            // Expected after 2 rotations:
            (new Vector2Int(1, 1), new Vector2Int(0, 0), Array.Empty<Area>()),
            // Expected after 3 rotations:
            (new Vector2Int(1, 1), new Vector2Int(0, 0), Array.Empty<Area>()),
        };
        
/*			 x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2 
			y           y           y           y
			-1          -1          -1          -1         
			0     o     0     x x o 0     x     0     o x x    
			1     x     1           1     x     1        
			2     x     2           2     o     2          
			|			|           |           |
  rotation: | bot-right | bot-left  | top-left  | top-right
x size:		| 1,3		| 3,1		| 1,3	    | 3,1
o center:   | 0,0		| 2,0       | 0,2       | 0,0 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(1, 3), new Vector2Int(0, 0), Array.Empty<Area>()),
            
            // Expected after 1 rotation:
            (new Vector2Int(3, 1), new Vector2Int(2, 0), Array.Empty<Area>()),
            // Expected after 2 rotations:
            (new Vector2Int(1, 3), new Vector2Int(0, 2), Array.Empty<Area>()),
            // Expected after 3 rotations:
            (new Vector2Int(3, 1), new Vector2Int(0, 0), Array.Empty<Area>()),
        };
        
/*			 x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2 	Calculate walkable with negative
			y           y           y           y				coordinates, but trim them down
			-1          -1          -1      .   -1         		in the final coordinates.
			0     . x   0   . . .   0     o .   0     x o    	
			1     . o   1     o x   1     x .   1     . . .  	Unsure if this changes anything --
			2     .     2           2           2          		probably not.
			|			|           |           |
  rotation: | bot-right | bot-left  | top-left  | top-right
x size:		| 2,2		| 2,2		| 2,2	    | 2,2
o center:   | 1,1		| 0,1       | 0,0       | 1,0
. walkable: | 0,0;1,2  	| 0,0;2,1   | 1,0;1,2   | 0,1;2,1 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(2, 2), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(1, 3))
            }),

            // Expected after 1 rotation:
            (new Vector2Int(2, 2), new Vector2Int(0, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(2, 1))
            }),
            // Expected after 2 rotations:
            (new Vector2Int(2, 2), new Vector2Int(0, 0), new[]
            {
                new Area(new Vector2Int(1, 0), new Vector2Int(1, 2))
            }),
            // Expected after 3 rotations:
            (new Vector2Int(2, 2), new Vector2Int(1, 0), new[]
            {
                new Area(new Vector2Int(0, 1), new Vector2Int(2, 1))
            }),
        };
        
/*			 x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2 
			y           y           y           y
			-1          -1          -1          -1         
			0     . o x 0     . .   0     x x . 0     x x  
			1     . x x 1     x o   1     x o . 1     o x  
			2           2     x x   2           2     . .  
			|			|           |           |
  rotation: | bot-right | bot-left  | top-left  | top-right
x size:		| 3,2		| 2,3		| 3,2	    | 2,3
o center:   | 1,0		| 1,1       | 1,1       | 0,1
. walkable: | 0,0;1,2  	| 0,0;2,1   | 2,0;1,2   | 0,2;2,1 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(3, 2), new Vector2Int(1, 0), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(1, 2))
            }),

            // Expected after 1 rotation:
            (new Vector2Int(2, 3), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(2, 1))
            }),
            // Expected after 2 rotations:
            (new Vector2Int(3, 2), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(2, 0), new Vector2Int(1, 2))
            }),
            // Expected after 3 rotations:
            (new Vector2Int(2, 3), new Vector2Int(0, 1), new[]
            {
                new Area(new Vector2Int(0, 2), new Vector2Int(2, 1))
            }),
        };
        
/*			 x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2 
			y           y           y           y
			-1          -1          -1          -1         
			0     . x x 0     x . . 0     . x x 0     x o .  
			1     . x o 1     x x x 1     o x . 1     x x x  
			2     x x . 2     . o x 2     x x . 2     . . x  
			|			|           |           |
  rotation: | bot-right | bot-left  | top-left  | top-right
x size:		| 3,3		| 3,3		| 3,3	    | 3,3
o center:   | 2,1		| 1,2       | 0,1       | 1,0
. walkable: | 0,0;1,2  	| 1,0;2,1   | 2,1;1,2   | 0,2;2,1
. walkable: | 2,2;1,1  	| 0,2;1,1   | 0,0;1,1   | 2,0;1,1 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(3, 3), new Vector2Int(2, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(1, 2)),
                new Area(new Vector2Int(2, 2), new Vector2Int(1, 1)),
            }),
            
            // Expected after 1 rotation:
            (new Vector2Int(3, 3), new Vector2Int(1, 2), new[]
            {
                new Area(new Vector2Int(1, 0), new Vector2Int(2, 1)),
                new Area(new Vector2Int(0, 2), new Vector2Int(1, 1)),
            }),
            // Expected after 2 rotations:
            (new Vector2Int(3, 3), new Vector2Int(0, 1), new[]
            {
                new Area(new Vector2Int(2, 1), new Vector2Int(1, 2)),
                new Area(new Vector2Int(0, 0), new Vector2Int(1, 1)),
            }),
            // Expected after 3 rotations:
            (new Vector2Int(3, 3), new Vector2Int(1, 0), new[]
            {
                new Area(new Vector2Int(0, 2), new Vector2Int(2, 1)),
                new Area(new Vector2Int(2, 0), new Vector2Int(1, 1)),
            }),
        };
        
/*			 x -1 0 1 2  x -1 0 1 2  x -1 0 1 2  x -1 0 1 2 
			y           y           y           y
			-1          -1          -1          -1         
			0     . . . 0     x . . 0     x x x 0     . . x		
			1     . o . 1     x o . 1     . o . 1     . o x 	
			2     x x x 2     x . . 2     . . . 2     . . x 	
			|			|           |           |				
  rotation: | bot-right | bot-left  | top-left  | top-right			
x size:		| 3,3		| 3,3		| 3,3	    | 3,3				
o center:   | 1,1		| 1,1       | 1,1       | 1,1
. walkable: | 0,0;3,2  	| 1,0;2,3   | 0,1;3,2   | 0,0;2,3 */
        yield return new object[]
        {
            // Initial values from blueprint:
            (new Vector2Int(3, 3), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(3, 2)),
            }),
            
            // Expected after 1 rotation:
            (new Vector2Int(3, 3), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(1, 0), new Vector2Int(2, 3)),
            }),
            // Expected after 2 rotations:
            (new Vector2Int(3, 3), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(0, 1), new Vector2Int(3, 2)),
            }),
            // Expected after 3 rotations:
            (new Vector2Int(3, 3), new Vector2Int(1, 1), new[]
            {
                new Area(new Vector2Int(0, 0), new Vector2Int(2, 3)),
            }),
        };
    }

    [Theory]
    [MemberData(nameof(GetExpectedRotationResultsByInitialStructureConfiguration))]
    public void RotateClockwise_ShouldHaveExpectedConfiguration_AfterEachRotation(
        (Vector2Int Size, Vector2Int CenterPoint, Area[] WalkableAreas) initialValues,
        (Vector2Int Size, Vector2Int CenterPoint, Area[] WalkableAreas) expectedAfter1Rotation,
        (Vector2Int Size, Vector2Int CenterPoint, Area[] WalkableAreas) expectedAfter2Rotations,
        (Vector2Int Size, Vector2Int CenterPoint, Area[] WalkableAreas) expectedAfter3Rotations)
    {
        var sut = Create(initialValues.Size, initialValues.CenterPoint, initialValues.WalkableAreas);
        (Vector2Int Size, Vector2Int CenterPoint, IList<Area> WalkableAreas) expectedAfter4Rotations =
            (sut.Size, sut.CenterPoint, sut.WalkableAreas);

        foreach (var expected in new[] { expectedAfter1Rotation, expectedAfter2Rotations, expectedAfter3Rotations })
        {
            sut.RotateClockwise();

            sut.Size.Should().Be(expected.Size);
            sut.CenterPoint.Should().Be(expected.CenterPoint);
            sut.WalkableAreas.Should().BeEquivalentTo(expected.WalkableAreas);
        }

        sut.RotateClockwise();

        sut.Size.Should().Be(expectedAfter4Rotations.Size);
        sut.CenterPoint.Should().Be(expectedAfter4Rotations.CenterPoint);
        sut.WalkableAreas.Should().BeEquivalentTo(expectedAfter4Rotations.WalkableAreas);
    }

    [Fact]
    public void WalkableAreas_ShouldBeTrimmedToTheSize()
    {
        var sut = Create(new Vector2Int(2, 2), Vector2Int.Zero, [new Area(0, 0, 5, 1)]);

        sut.WalkableAreas.Should().Equal(new Area(0, 0, 2, 1));
        sut.Blueprint.WalkableAreas.Should().Equal([new Area(0, 0, 5, 1)], "the blueprint keeps the original data");
    }

    [Fact]
    public void WalkablePositionsAt_ShouldOffsetByThePrimaryPosition_AndRelativeSizeShouldExcludeThem()
    {
        var sut = Create(new Vector2Int(3, 2), Vector2Int.Zero, [new Area(0, 0, 1, 2)]);

        sut.WalkablePositionsAt(new Vector2Int(10, 20)).Should()
            .BeEquivalentTo([new Vector2Int(10, 20), new Vector2Int(10, 21)]);
        sut.RelativeSize.Should().Be(new Area(1, 0, 2, 2));
    }

    [Fact]
    public void RotatedClockwise_ShouldCycleThroughAllRotations()
    {
        var rotation = IsometricRotation.BottomRight;

        rotation = rotation.RotatedClockwise();
        rotation.Should().Be(IsometricRotation.BottomLeft);
        rotation = rotation.RotatedClockwise();
        rotation.Should().Be(IsometricRotation.TopLeft);
        rotation = rotation.RotatedClockwise();
        rotation.Should().Be(IsometricRotation.TopRight);
        rotation = rotation.RotatedClockwise();
        rotation.Should().Be(IsometricRotation.BottomRight);
    }
}
