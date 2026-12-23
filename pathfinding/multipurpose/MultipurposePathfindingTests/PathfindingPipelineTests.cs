using System.Diagnostics.CodeAnalysis;
using AutoFixture;
using AutoFixture.AutoMoq;
using FluentAssertions;
using DijkstraMap;
using LowAgeCommon;
using MultipurposePathfinding;

namespace MultipurposePathfindingTests;

// TODO add a scenario for handling units standing on top of high ground

[SuppressMessage("Usage", "xUnit1026:Theory methods should use all of their parameters")]
public class PathfindingPipelineTests
{
    private readonly Configuration _config = new();
    private readonly Vector2Int _startingPoint = new(0, 0);
    private const float SearchRange = 1000f;

    private readonly IFixture _fixture = new Fixture()
        .Customize(new AutoMoqCustomization
        {
            ConfigureMembers = true
        });

    private Pathfinding _pathfinding;
    private bool _pathfindingInitialized = false;

    private readonly Dictionary<Guid, PathfindingEntity> _entities = new();
    private readonly Dictionary<Guid, IEnumerable<Vector2Int>> _walkablePositionsByEntityId = new();
    private readonly Dictionary<Guid, IList<IEnumerable<Vector2Int>>> _ascendablesByEntityId = new();
    private readonly Dictionary<Guid, IEnumerable<Vector2Int>> _highGroundsByEntityId = new();

    public PathfindingPipelineTests()
    {
        _config.MapSize = new Vector2Int(10, 10);
        _config.MaxNumberOfTeams = 2;
        _config.SupportedConnectors =
        [
            LowHighGroundConnector.Default,
            new LowHighGroundConnector(10, int.MaxValue),
            new LowHighGroundConnector(10, 250),
        ];
        _pathfinding = new Pathfinding();
        var initialPositionsAndTerrainIndexes = IterateVector2Int
            .Positions(_config.MapSize)
            .Select(position => (position, new Terrain(0)))
            .ToList();
        _pathfinding.Initialize(initialPositionsAndTerrainIndexes, _config);
        _pathfinding.FinishedInitializing += OnPathfindingInitialized;
        while (_pathfindingInitialized is false)
        {
            _pathfinding.IterateInitialization(0.01f);
        }
    }

    private void OnPathfindingInitialized() => _pathfindingInitialized = true;

    #region Simple Scenarios: Occupation

    public static IEnumerable<object[]> GetExpectedOccupations()
    {
        yield return
        [
            1, // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(2, 1),
            // Expected:
            new[]
            {
                new Vector2Int(4, 3), new Vector2Int(5, 3),
            }
        ];

        yield return
        [
            2, // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(1, 2),
            // Expected:
            new[]
            {
                new Vector2Int(4, 3),
                new Vector2Int(4, 4),
            }
        ];

        yield return
        [
            3, // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(2, 1),
            // Expected:
            new[]
            {
                new Vector2Int(3, 2), new Vector2Int(4, 2), new Vector2Int(5, 2),
                new Vector2Int(3, 3), new Vector2Int(4, 3), new Vector2Int(5, 3),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray()
        ];

        yield return
        [
            4, // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(1, 2),
            // Expected:
            new[]
            {
                new Vector2Int(3, 2), new Vector2Int(4, 2),
                new Vector2Int(3, 3), new Vector2Int(4, 3),
                new Vector2Int(3, 4), new Vector2Int(4, 4),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray()
        ];

        yield return
        [
            5, // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(2, 1),
            // Expected:
            new[]
            {
                new Vector2Int(2, 1), new Vector2Int(3, 1), new Vector2Int(4, 1), new Vector2Int(5, 1),
                new Vector2Int(2, 2), new Vector2Int(3, 2), new Vector2Int(4, 2), new Vector2Int(5, 2),
                new Vector2Int(2, 3), new Vector2Int(3, 3), new Vector2Int(4, 3), new Vector2Int(5, 3),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray()
        ];

        yield return
        [
            5, // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(1, 2),
            // Expected:
            new[]
            {
                new Vector2Int(2, 1), new Vector2Int(3, 1), new Vector2Int(4, 1),
                new Vector2Int(2, 2), new Vector2Int(3, 2), new Vector2Int(4, 2),
                new Vector2Int(2, 3), new Vector2Int(3, 3), new Vector2Int(4, 3),
                new Vector2Int(2, 4), new Vector2Int(3, 4), new Vector2Int(4, 4),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray()
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupations))]
    public void Pathfinding_ShouldCalculateSimpleOccupation_ForPathfindingSizes(
        int scenario,
        PathfindingSize pathfindingSize,
        Vector2Int entityPrimaryPosition, Vector2Int entitySize,
        Vector2Int[] expectedOccupiedPositions)
    {
        SetupAddingEntityInstance(entityPrimaryPosition, entitySize);

        var availablePoints = GetAvailablePointsFor(pathfindingSize);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedPositions, CheckElevation.LowGround,
            scenario.ToString());
    }

    #endregion Simple Scenarios: Occupation

    // Complex scenarios: https://docs.google.com/spreadsheets/d/1xS9WhIgo9qVJ2o4FQVnh4gza8S7z9xdcyz47uD-CGVQ/edit?usp=sharing
    // Legend:
    //   o - high ground
    //   / - top ascendable
    //   . - bottom ascendable
    //   x - low ground occupied (o, / and . implicitly occupy low ground)
    //   X - high ground occupied
    //   ~ - places where low ground must be unoccupied
    //   - - no connection is allowed between these points
    //   w - walkable positions
    //   # - inaccessible
    //   m - indicates terrain value (m = mountains)

    #region Complex Scenarios: 1. Long Stairs

    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForLongStairs()
    {
        yield return
        [
            "B2", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 5), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            }
        ];
        
        yield return
        [
            "N2", // Scenario
            new PathfindingSize(1),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(6, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(7, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(3, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            }
        ];

        yield return
        [
            "Z2", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 6), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 7), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            }
        ];

        yield return
        [
            "AL2", // Scenario
            new PathfindingSize(1),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(3, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            }
        ];
        
        yield return
        [
            "B14", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 5), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),

                new(3, 3), new(3, 4), new(3, 5), new(3, 6), new(3, 7),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 3),
                new(6, 4),
                new(6, 5),
                new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3),
                new(4, 4), new(5, 4),
                new(4, 5), new(5, 5),
                new(4, 6), new(5, 6),
            }
        ];

        yield return
        [
            "N14", // Scenario
            new PathfindingSize(2),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(6, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(7, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(3, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),

                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2),
                new(2, 3), new(2, 4), new(2, 5),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 5), new(4, 5), new(5, 5), new(6, 5),
            },
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(7, 5),
            }
        ];

        yield return
        [
            "Z14", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 6), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 7), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),

                new(3, 2), new(4, 2), new(5, 2), new(6, 2),
                new(3, 3), new(3, 4), new(3, 5), new(3, 6),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 3), new(6, 4), new(6, 5), new(6, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3),
                new(4, 4), new(5, 4),
                new(4, 5), new(5, 5),
                new(4, 6), new(5, 6),
                new(4, 7), new(5, 7), new(6, 7),
            }
        ];

        yield return
        [
            "AL14", // Scenario
            new PathfindingSize(2),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(3, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),

                new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(7, 3), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            },
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4),
            }
        ];

        yield return
        [
            "B26", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 5), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),

                new(2, 2), new(3, 2), new(5, 2), new(6, 2),
                new(2, 3), new(3, 3),
                new(2, 4), new(3, 4),
                new(2, 5), new(3, 5),
                new(2, 6), new(3, 6),
                new(2, 7), new(3, 7),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 3), new(6, 3),
                new(5, 4), new(6, 4),
                new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3),
                new(4, 4),
                new(4, 5),
            }
        ];

        yield return
        [
            "N26", // Scenario
            new PathfindingSize(3),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(6, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(7, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(3, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),

                new(1, 1), new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1),
                new(1, 2), new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2),
                new(1, 3), new(2, 3),
                new(1, 4), new(2, 4),
                new(1, 5), new(2, 5),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 4), new(4, 4), new(5, 4), new(6, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5),
            },
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(7, 4),
                new(7, 5),
            }
        ];

        yield return
        [
            "Z26", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(3, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 6), new Vector2Int(3, 1)),
                new Area(new Vector2Int(4, 7), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
                new(4, 7), new(5, 7), new(6, 7),

                new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1),
                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2),
                new(2, 3), new(3, 3),
                new(2, 4), new(3, 4),
                new(2, 5), new(3, 5),
                new(2, 6), new(3, 6),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 3), new(6, 3),
                new(5, 4), new(6, 4),
                new(5, 5), new(6, 5),
                new(5, 6), new(6, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3),
                new(4, 4),
                new(4, 5),
                new(4, 6),
                new(4, 7), new(5, 7), new(6, 7),
            }
        ];

        yield return
        [
            "AL26", // Scenario
            new PathfindingSize(3),
            new Vector2Int(3, 3), new Vector2Int(5, 3), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 3)),
                new Area(new Vector2Int(3, 3), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 3))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),

                new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1), new(7, 1),
                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(2, 4), new(2, 5),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 3), new(7, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            },
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3), new(5, 3),
            }
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForLongStairs))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForLongStairs(
        string scenario,
        PathfindingSize pathfindingSize,
        Vector2Int entityPrimaryPosition, Vector2Int entitySize,
        Area[] ascendables,
        Area[] highGrounds,
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
    {
        SetupAddingEntityInstance(entityPrimaryPosition, entitySize, Team.Default, false, 
            null,
            ascendables.Select(x => x.ToVectors()).ToList(),
            highGrounds.SelectMany(x => x.ToVectors()).ToHashSet());

        var availablePoints = GetAvailablePointsFor(pathfindingSize);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);
    }

    #endregion Complex Scenarios: 1. Long Stairs

    #region Complex Scenarios: 2. Gates

    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForGates()
    {
        yield return
        [
            "B38", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(4, 1), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(2, 1))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 1))
            },

            // Expected:
            new[] // Occupation: low ground
            {
                new Vector2Int(4, 3), new Vector2Int(5, 3), new Vector2Int(6, 3), new Vector2Int(7, 3),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new[] // Free high ground
            {
                new Vector2Int(4, 3), new Vector2Int(5, 3), new Vector2Int(6, 3), new Vector2Int(7, 3),
            }
        ];

        yield return
        [
            "N38", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(1, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 2))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 4))
            },

            // Expected:
            new[] // Occupation: low ground
            {
                new Vector2Int(4, 3),
                new Vector2Int(4, 4),
                new Vector2Int(4, 5),
                new Vector2Int(4, 6),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new[] // Free high ground
            {
                new Vector2Int(4, 3),
                new Vector2Int(4, 4),
                new Vector2Int(4, 5),
                new Vector2Int(4, 6),
            }
        ];

        yield return
        [
            "B50", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(4, 1), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(2, 1))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 1))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 2), new(4, 2), new(6, 2), new(7, 2),
                new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 3), new(6, 3), new(7, 3),
            },
            new Vector2Int[] // Free high ground
            {
                new(5, 3),
            }
        ];

        yield return
        [
            "N50", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(1, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 2))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 2), new(4, 2),
                new(3, 3), new(4, 3),
                new(4, 4),
                new(3, 5), new(4, 5),
                new(3, 6), new(4, 6),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 3),
                new(4, 5),
                new(4, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 4),
            }
        ];

        yield return
        [
            "B62", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(4, 1), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(2, 1))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 1))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1), new(7, 1),
                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(2, 3), new(3, 3), new(4, 3), new(5, 3), new(6, 3), new(7, 3),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3)
            },
            Array.Empty<Vector2Int>() // Free high ground
        ];

        yield return
        [
            "N62", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(1, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 2))
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(1, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 1), new(3, 1), new(4, 1),
                new(2, 2), new(3, 2), new(4, 2),
                new(2, 3), new(3, 3), new(4, 3),
                new(2, 4), new(3, 4), new(4, 4),
                new(2, 5), new(3, 5), new(4, 5),
                new(2, 6), new(3, 6), new(4, 6),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 3),
                new(4, 4),
                new(4, 5),
                new(4, 6),
            },
            Array.Empty<Vector2Int>() // Free high ground
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForGates))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForGates(
        string scenario,
        PathfindingSize pathfindingSize,
        Vector2Int entityPrimaryPosition, Vector2Int entitySize,
        Area[] ascendables,
        Area[] highGrounds,
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
    {
        SetupAddingEntityInstance(entityPrimaryPosition, entitySize, Team.Default, false, 
            null, 
            ascendables.Select(x => x.ToVectors()).ToList(),
            highGrounds.SelectMany(x => x.ToVectors()).ToHashSet());

        var availablePoints = GetAvailablePointsFor(pathfindingSize);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);
    }

    #endregion Complex Scenarios: 2. Gates

    #region Complex Scenarios: 3. Enclosed Base

    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForEnclosedBase()
    {
        yield return
        [
            "B74", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),
            }
        ];

        yield return
        [
            "N74", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(7, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            }
        ];

        yield return
        [
            "Z74", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 6), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),
            }
        ];

        yield return
        [
            "AL74", // Scenario
            new PathfindingSize(1),
            new Vector2Int(4, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            }
        ];

        yield return
        [
            "B86", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),

                new(3, 2), new(4, 2), new(7, 2), new(8, 2),
                new(3, 3), new(3, 4), new(3, 5), new(3, 6),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(8, 3), new(8, 4), new(8, 5), new(8, 6),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
            }
        ];

        yield return
        [
            "N86", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(7, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),

                new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(3, 3), new(3, 4), new(3, 5), new(3, 6), new(3, 7),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(7, 3),
                new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6),
            }
        ];

        yield return
        [
            "Z86", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 6), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),

                new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2), new(8, 2),
                new(3, 3), new(3, 4), new(3, 5), new(3, 6),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(8, 3), new(8, 4), new(8, 5),
                new(4, 6), new(7, 6), new(8, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(5, 6), new(6, 6),
            }
        ];

        yield return
        [
            "AL86", // Scenario
            new PathfindingSize(2),
            new Vector2Int(4, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),

                new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(3, 3), new(3, 6), new(3, 7),
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(7, 3), new(7, 4), new(7, 5), new(7, 6), new(7, 7),
                new(4, 7), new(5, 7), new(6, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(4, 5), new(5, 5), new(6, 5),
                new(4, 6), new(5, 6), new(6, 6),
            }
        ];

        yield return
        [
            "B98", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 3), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),

                new(2, 1), new(3, 1), new(4, 1), new(6, 1), new(7, 1),
                new(2, 2), new(3, 2), new(4, 2), new(6, 2), new(7, 2),
                new(2, 3), new(3, 3),
                new(2, 4), new(3, 4),
                new(2, 5), new(3, 5),
                new(2, 6), new(3, 6),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(7, 3), new(8, 3),
                new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
            }
        ];

        yield return
        [
            "N98", // Scenario
            new PathfindingSize(3),
            new Vector2Int(3, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(3, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 3), new(4, 3), new(5, 3), new(6, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4),
                new(3, 5), new(4, 5), new(5, 5), new(6, 5),
                new(3, 6), new(4, 6), new(5, 6), new(6, 6),
                new(3, 7), new(4, 7), new(5, 7), new(6, 7),

                new(1, 1), new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1),
                new(1, 2), new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2),
                new(1, 3), new(2, 3),
                new(1, 4), new(2, 4),
                new(1, 5), new(2, 5),
                new(1, 6), new(2, 6),
                new(1, 7), new(2, 7),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 3), new(6, 3),
                new(5, 5), new(6, 5),
                new(3, 6), new(4, 6), new(5, 6), new(6, 6),
                new(3, 7), new(4, 7), new(5, 7), new(6, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(3, 3), new(4, 3),
                new(3, 4), new(4, 4), new(5, 4), new(6, 4),
                new(3, 5), new(4, 5),
            }
        ];

        yield return
        [
            "Z98", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(5, 4), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(5, 6), new Vector2Int(3, 1)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(5, 4))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3), new(8, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4), new(8, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), new(8, 6),

                new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1), new(7, 1),
                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(2, 3), new(3, 3),
                new(2, 4), new(3, 4),
                new(2, 5), new(3, 5),
                new(2, 6), new(3, 6),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(7, 3), new(8, 3),
                new(7, 4), new(8, 4),
                new(4, 5), new(6, 5), new(7, 5), new(8, 5),
                new(4, 6), new(6, 6), new(7, 6), new(8, 6),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3), new(6, 3),
                new(4, 4), new(5, 4), new(6, 4),
                new(5, 5),
                new(5, 6),
            }
        ];

        yield return
        [
            "AL98", // Scenario
            new PathfindingSize(3),
            new Vector2Int(4, 3), new Vector2Int(4, 5), // Position & size
            new[] // Ascendable
            {
                new Area(new Vector2Int(4, 4), new Vector2Int(1, 3)),
            },
            new[] // High ground
            {
                new Area(new Vector2Int(4, 3), new Vector2Int(4, 5))
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 3), new(5, 3), new(6, 3), new(7, 3),
                new(4, 4), new(5, 4), new(6, 4), new(7, 4),
                new(4, 5), new(5, 5), new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),

                new(2, 1), new(3, 1), new(4, 1), new(5, 1), new(6, 1), new(7, 1),
                new(2, 2), new(3, 2), new(4, 2), new(5, 2), new(6, 2), new(7, 2),
                new(2, 3), new(3, 3),
                new(2, 5), new(3, 5),
                new(2, 6), new(3, 6),
                new(2, 7), new(3, 7),
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 3), new(7, 3),
                new(6, 4), new(7, 4),
                new(6, 5), new(7, 5),
                new(4, 6), new(5, 6), new(6, 6), new(7, 6),
                new(4, 7), new(5, 7), new(6, 7), new(7, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 3), new(5, 3),
                new(4, 4), new(5, 4),
                new(4, 5), new(5, 5),
            }
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForEnclosedBase))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEnclosedBase(
        string scenario,
        PathfindingSize pathfindingSize,
        Vector2Int entityPrimaryPosition, Vector2Int entitySize,
        Area[] ascendables,
        Area[] highGrounds,
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
    {
        SetupAddingEntityInstance(entityPrimaryPosition, entitySize, Team.Default, false, 
            null, 
            ascendables.Select(x => x.ToVectors()).ToList(),
            highGrounds.SelectMany(x => x.ToVectors()).ToHashSet());

        var availablePoints = GetAvailablePointsFor(pathfindingSize);
        
        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);
    }

    #endregion Complex Scenarios: 3. Enclosed Base

    #region Complex Scenarios: 4. Diagonals

    public static IEnumerable<object[]> GetExpectedConnectionsForDiagonals()
    {
        yield return
        [
            "B110", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(8, 3),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(4, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(5, 8),
                    new Vector2Int(1, 1), [], []
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(8, 2), false), (new Vector2Int(7, 3), false)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(3, 5), false)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(6, 8), false)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(7, 1), false), (new Vector2Int(6, 2), false)), 
            },
        ];
        
        yield return
        [
            "B122", // Scenario
            new PathfindingSize(2),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(8, 3),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(4, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(5, 8),
                    new Vector2Int(1, 1), [], []
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(5, 5), false), (new Vector2Int(4, 6), false)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(3, 2), false), (new Vector2Int(4, 3), false)), 
            },
        ];
        
        yield return
        [
            "B134", // Scenario
            new PathfindingSize(3),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(8, 3),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(4, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(5, 8),
                    new Vector2Int(1, 1), [], []
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(4, 2), false), (new Vector2Int(5, 3), false)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(3, 1), false), (new Vector2Int(4, 2), false)), 
            },
        ];

        yield return
        [
            "N110", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(3, 4),
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 1))
                    ],
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 4))
                    ]
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(3, 3),
                    [],
                    [
                        new Area(new Vector2Int(3, 4), new Vector2Int(3, 3))
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 2),
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 2))
                    ]
                ),
                (
                    new Vector2Int(4, 8),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(4, 8), new Vector2Int(1, 1))
                    ]
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(5, 7), true), (new Vector2Int(4, 8), true)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(4, 6), true), (new Vector2Int(5, 7), true)), 
                ((new Vector2Int(1, 1), false), (new Vector2Int(2, 2), true)), 
            }
        ];
        
        yield return
        [
            "N122", // Scenario
            new PathfindingSize(2),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(3, 4),
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 1))
                    ],
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 4))
                    ]
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(3, 3),
                    [],
                    [
                        new Area(new Vector2Int(3, 4), new Vector2Int(3, 3))
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 2),
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 2))
                    ]
                ),
                (
                    new Vector2Int(4, 8),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(4, 8), new Vector2Int(1, 1))
                    ]
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(4, 5), true), (new Vector2Int(5, 6), true)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(2, 4), true), (new Vector2Int(3, 5), true)), 
                ((new Vector2Int(1, 1), false), (new Vector2Int(2, 2), true)), 
            }
        ];
        
        yield return
        [
            "N134", // Scenario
            new PathfindingSize(3),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(3, 4),
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 1))
                    ],
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(3, 4))
                    ]
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(3, 3),
                    [],
                    [
                        new Area(new Vector2Int(3, 4), new Vector2Int(3, 3))
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 2),
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 2))
                    ]
                ),
                (
                    new Vector2Int(4, 8),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(4, 8), new Vector2Int(1, 1))
                    ]
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(2, 3), true), (new Vector2Int(3, 4), true)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(2, 2), true), (new Vector2Int(2, 3), true)), 
                ((new Vector2Int(1, 0), false), (new Vector2Int(2, 1), false)), 
            }
        ];
        
        yield return
        [
            "Z110", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(1, 1),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(1, 1), new Vector2Int(1, 1))
                    ],
                    []
                ),
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(2, 2), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(5, 1),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(5, 1), new Vector2Int(1, 1))
                    ],
                    []
                ),
                (
                    new Vector2Int(4, 2),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(4, 2), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(1, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(4, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(4, 5),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(4, 5), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(7, 4),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(8, 5),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(8, 4),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 4), new Vector2Int(1, 1))
                    ],
                    []
                ),
                (
                    new Vector2Int(7, 5),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(7, 5), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(1, 8),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(1, 7),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(1, 7), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(5, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(4, 8),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(5, 8),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(5, 8), new Vector2Int(1, 1))
                    ],
                    []
                ),
                
                (
                    new Vector2Int(8, 7),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(7, 8),
                    new Vector2Int(1, 1), [], []
                ),
                (
                    new Vector2Int(7, 7),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(1, 1))
                    ],
                    []
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(1, 1))
                    ],
                    []
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(2, 4), true), (new Vector2Int(1, 5), false)), 
                ((new Vector2Int(5, 4), false), (new Vector2Int(4, 5), true)), 
                ((new Vector2Int(8, 4), true), (new Vector2Int(7, 5), true)), 
                ((new Vector2Int(1, 7), true), (new Vector2Int(2, 8), false)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(5, 8), true)), 
                ((new Vector2Int(7, 7), true), (new Vector2Int(8, 8), true)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(1, 1), true), (new Vector2Int(2, 2), true)), 
                ((new Vector2Int(5, 1), true), (new Vector2Int(4, 2), true)), 
                ((new Vector2Int(2, 1), false), (new Vector2Int(1, 2), false)), 
                ((new Vector2Int(4, 1), false), (new Vector2Int(5, 2), false)), 
            }
        ];
        
        yield return
        [
            "AL110", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Area[], Area[])[]
            {
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 1))
                    ]
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(3, 4), new Vector2Int(1, 1))
                    ]
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(1, 1))
                    ]
                ),
                
                (
                    new Vector2Int(6, 2),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(6, 2), new Vector2Int(1, 1))
                    ]
                ),
                (
                    new Vector2Int(7, 3),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(7, 3), new Vector2Int(1, 1))
                    ]
                ),
                (
                    new Vector2Int(8, 4),
                    new Vector2Int(1, 1),
                    [],
                    [
                        new Area(new Vector2Int(8, 4), new Vector2Int(1, 1))
                    ]
                ),
            },
            // Expected:
            new[] // Non connected diagonal pairs
            {
                ((new Vector2Int(3, 3), false), (new Vector2Int(4, 4), false)), 
                ((new Vector2Int(2, 4), false), (new Vector2Int(3, 5), false)), 
                
                ((new Vector2Int(7, 2), false), (new Vector2Int(6, 3), false)), 
                ((new Vector2Int(8, 3), false), (new Vector2Int(7, 4), false)), 
            },
            new[] // Connected diagonal pairs
            {
                ((new Vector2Int(4, 2), false), (new Vector2Int(5, 3), false)), 
                ((new Vector2Int(1, 5), false), (new Vector2Int(2, 6), false)), 
                
                ((new Vector2Int(6, 1), false), (new Vector2Int(5, 2), false)), 
                ((new Vector2Int(9, 4), false), (new Vector2Int(8, 5), false)), 
            }
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedConnectionsForDiagonals))]
    public void Pathfinding_ShouldCalculateConnections_ForDiagonals(
        string scenario,
        PathfindingSize pathfindingSize,
        (Vector2Int, Vector2Int, Area[], Area[])[] entities,
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedNonConnectedDiagonalPairs,
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedConnectedDiagonalPairs)
    {
        foreach (var (pos, size, ascendables, highGrounds) in entities)
        {
            SetupAddingEntityInstance(pos, size, Team.Default, false, 
                null,
                ascendables.Select(x => x.ToVectors()).ToList(),
                highGrounds.SelectMany(x => x.ToVectors()).ToHashSet());
        }
        
        GetAvailablePointsFor(pathfindingSize);
        
        ExpectedPositionsShouldBeConnected(pathfindingSize, expectedNonConnectedDiagonalPairs, 
            expectedConnectedDiagonalPairs, scenario);
    }

    #endregion Complex Scenarios: 4. Diagonals

    #region Complex Scenarios: 5. Complex Stairs
    
    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForComplexStairs()
    {
        yield return
        [
            "B146", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 2),
                    new Vector2Int(1, 7),
                    Team.Default, 
                    false,
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 5)), 
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 7)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(1, 1)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(3, 5),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(4, 3), new Vector2Int(3, 5)), 
                    ], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(5, 3),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(3, 4), new Vector2Int(5, 3)), 
                    ], []
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(7, 1),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(3, 5), new Vector2Int(5, 1)), 
                        new Area(new Vector2Int(2, 5), new Vector2Int(7, 1)), 
                    ], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
                new(5, 8), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
                new(5, 8), 
            },
            Array.Empty<((Vector2Int, bool), (Vector2Int, bool))>(), // Non connected position pairs,
            new[] // Connected position pairs
            {
                ((new Vector2Int(1, 4), false), (new Vector2Int(2, 5), true)), 
            },
        ];

        yield return
        [
            "B158", // Scenario
            new PathfindingSize(2),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 2),
                    new Vector2Int(1, 7),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 5)), 
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 7)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(1, 1)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(3, 5),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(4, 3), new Vector2Int(3, 5)), 
                    ], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(5, 3),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(3, 4), new Vector2Int(5, 3)), 
                    ], []
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(7, 1),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(3, 5), new Vector2Int(5, 1)), 
                        new Area(new Vector2Int(2, 5), new Vector2Int(7, 1)), 
                    ], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
                new(5, 8), 
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), new(8, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
                new(5, 8), 
            },
            Array.Empty<((Vector2Int, bool), (Vector2Int, bool))>(), // Non connected position pairs,
            new[] // Connected position pairs
            {
                ((new Vector2Int(1, 4), false), (new Vector2Int(2, 5), true)), 
            },
        ];
        
        yield return
        [
            "B170", // Scenario
            new PathfindingSize(3),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 2),
                    new Vector2Int(1, 7),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 5)), 
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 7)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(1, 1)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(3, 5),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(4, 3), new Vector2Int(3, 5)), 
                    ], []
                ),
                (
                    new Vector2Int(3, 4),
                    new Vector2Int(5, 3),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(3, 3)), 
                        new Area(new Vector2Int(3, 4), new Vector2Int(5, 3)), 
                    ], []
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(7, 1),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(3, 5), new Vector2Int(5, 1)), 
                        new Area(new Vector2Int(2, 5), new Vector2Int(7, 1)), 
                    ], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(8, 5), new(5, 8), 
            },
            new Vector2Int[] // Free high ground
            {
                new(5, 2), 
                new(4, 3), new(5, 3), new(6, 3), 
                new(3, 4), new(4, 4), new(5, 4), new(6, 4), new(7, 4), 
                new(2, 5), new(3, 5), new(4, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                new(4, 7), new(5, 7), new(6, 7), 
            },
            Array.Empty<((Vector2Int, bool), (Vector2Int, bool))>(), // Non connected position pairs,
            new[] // Connected position pairs
            {
                ((new Vector2Int(1, 4), false), (new Vector2Int(2, 5), true)), 
            },
        ];
        
        yield return
        [
            "N146", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(4, 2),
                    new Vector2Int(4, 1),
                    Team.Default, 
                    false,
                    [
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(4, 2), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 2), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 5),
                    Team.Default, 
                    false,
                    [],
                    [
                        new Area(new Vector2Int(7, 2), new Vector2Int(1, 5)), 
                    ]
                ),
                (
                    new Vector2Int(4, 6),
                    new Vector2Int(4, 1),
                    Team.Default, 
                    false,
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(4, 6), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 6), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(5, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(1, 5),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 8),
                    new Vector2Int(6, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 7),
                    new Vector2Int(1, 2),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                
                new(2, 4), new(3, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(2, 5), 
                new(2, 6), 
                new(2, 7), new(7, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), new(7, 8), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
            },
            new[] // Non connected position pairs
            {
                // Top stair level
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 7), false), (new Vector2Int(5, 6), true)), 
            },
            new[] // Connected position pairs
            {
                // Bottom stair level
                ((new Vector2Int(3, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(5, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(3, 6), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(3, 7), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(4, 6), true)), 
            },
        ];
        
        yield return
        [
            "N158", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(4, 2),
                    new Vector2Int(4, 1),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(4, 2), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 2), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 5),
                    Team.Default,  
                    false,
                    [],
                    [
                        new Area(new Vector2Int(7, 2), new Vector2Int(1, 5)), 
                    ]
                ),
                (
                    new Vector2Int(4, 6),
                    new Vector2Int(4, 1),
                    new Team(2), 
                    false,
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(4, 6), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 6), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(5, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(1, 5),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 8),
                    new Vector2Int(6, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 7),
                    new Vector2Int(1, 2),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                
                new(2, 4), new(3, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(2, 5), 
                new(2, 6), 
                new(2, 7), new(7, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), new(7, 8), 
                
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), 
                new(3, 6), 
                new(3, 7), new(4, 7), new(5, 7), new(6, 7), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
            },
            new[] // Non connected position pairs
            {
                // Top stair level
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 7), false), (new Vector2Int(5, 6), true)), 
                
                // Bottom stair level
                ((new Vector2Int(3, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(5, 5), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(3, 6), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(3, 7), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(4, 6), true)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(4, 6), true)), 
            },
            Array.Empty<((Vector2Int, bool), (Vector2Int, bool))>(), // Connected position pairs
        ];
        
        yield return
        [
            "N170", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(4, 2),
                    new Vector2Int(4, 1),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(5, 2), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(4, 2), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 2), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(7, 2),
                    new Vector2Int(1, 5),
                    Team.Default,  
                    false,
                    [],
                    [
                        new Area(new Vector2Int(7, 2), new Vector2Int(1, 5)), 
                    ]
                ),
                (
                    new Vector2Int(4, 6),
                    new Vector2Int(4, 1),
                    Team.Default, 
                    false,
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 1)), 
                        new Area(new Vector2Int(1, 6), new Vector2Int(1, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 6), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(5, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(1, 5),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(2, 8),
                    new Vector2Int(6, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 7),
                    new Vector2Int(1, 2),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(4, 6), new(5, 6), new(6, 6), new(7, 6), 
                
                new(2, 4), new(3, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(2, 5), 
                new(1, 6), new(2, 6), 
                new(2, 7), new(7, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), new(7, 8), 
                
                new(3, 5), new(4, 5), new(5, 5), new(6, 5), 
                new(3, 6), new(4, 6),
                new(3, 7), new(4, 7), new(5, 7), new(6, 7), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(4, 2), new(5, 2), new(6, 2), new(7, 2), 
                new(7, 3), 
                new(7, 4), 
                new(7, 5), 
                new(1, 6), new(5, 6), new(6, 6), new(7, 6), 
            },
            new[] // Non connected position pairs
            {
                // Top stair level
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(4, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(5, 7), false), (new Vector2Int(5, 6), true)), 
                ((new Vector2Int(6, 7), false), (new Vector2Int(5, 6), true)), 
            },
            new[] // Connected position pairs
            {
                // Bottom stair level
                ((new Vector2Int(0, 5), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(1, 5), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(2, 5), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(0, 6), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(2, 6), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(0, 7), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(1, 7), false), (new Vector2Int(1, 6), true)), 
                ((new Vector2Int(2, 7), false), (new Vector2Int(1, 6), true)), 
            },
        ];
        
        yield return
        [
            "Z146", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 3),
                    new Vector2Int(1, 4),
                    Team.Default,  
                    false,
                    [
                        new Area(new Vector2Int(5, 4), new Vector2Int(1, 2)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(6, 3),
                    new Vector2Int(2, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 3),
                    new Vector2Int(1, 4),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(6, 6),
                    new Vector2Int(2, 1),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 3), new(6, 3), new(7, 3), 
                new(5, 4), new(7, 4), 
                new(5, 5), new(7, 5), 
                new(5, 6), new(6, 6), new(7, 6), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(5, 3), 
                new(5, 4), 
                new(5, 5), 
                new(5, 6), 
            },
            new[] // Non connected position pairs
            {
                // High-ground point
                ((new Vector2Int(4, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(5, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 3), true)), 
            },
            new[] // Connected position pairs
            {
                // Ascendables
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 4), true)), 

                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 6), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 5), true)), 
            },
        ];
        
        yield return
        [
            "Z158", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 3),
                    new Vector2Int(1, 4),
                    new Team(2),  
                    false,
                    [
                        new Area(new Vector2Int(5, 4), new Vector2Int(1, 2)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(5, 3),
                    new Vector2Int(3, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 3),
                    new Vector2Int(1, 4),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(3, 1),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 3), new(6, 3), new(7, 3), 
                new(5, 4), new(7, 4), 
                new(5, 5), new(7, 5), 
                new(5, 6), new(6, 6), new(7, 6), 
                
                new(6, 4),
                new(6, 5),
            },
            new Vector2Int[] // Occupation: high ground
            {
                // Not actually occupied, just inaccessible.
                new(5, 3), 
                new(5, 4), 
                new(5, 5), 
                new(5, 6), 
            },
            Array.Empty<Vector2Int>(), // Free high ground
            new[] // Non connected position pairs
            {
                // High-ground point
                ((new Vector2Int(4, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(5, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 3), true)), 
                
                // Ascendables
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 4), true)), 

                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 6), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 5), true)), 
            },
            Array.Empty<((Vector2Int, bool), (Vector2Int, bool))>(), // Connected position pairs
        ];
        
        yield return
        [
            "Z170", // Scenario
            new PathfindingSize(1),
            new (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] // Position, size, team, is opened, ascendables, high grounds
            {
                (
                    new Vector2Int(5, 3),
                    new Vector2Int(1, 4),
                    new Team(2),  
                    true,
                    [
                        new Area(new Vector2Int(5, 4), new Vector2Int(1, 2)), 
                    ],
                    [
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(6, 3),
                    new Vector2Int(2, 1),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(7, 3),
                    new Vector2Int(1, 4),
                    Team.Default, false, [], []
                ),
                (
                    new Vector2Int(6, 6),
                    new Vector2Int(2, 1),
                    Team.Default, false, [], []
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(5, 3), new(6, 3), new(7, 3), 
                new(5, 4), new(7, 4), 
                new(5, 5), new(7, 5), 
                new(5, 6), new(6, 6), new(7, 6), 
            },
            Array.Empty<Vector2Int>(), // Occupation: high ground
            new Vector2Int[] // Free high ground
            {
                new(5, 3), 
                new(5, 4), 
                new(5, 5), 
                new(5, 6), 
            },
            new[] // Non connected position pairs
            {
                // High-ground point
                ((new Vector2Int(4, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(5, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 2), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 3), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 3), true)), 
            },
            new[] // Connected position pairs
            {
                // Ascendables
                ((new Vector2Int(4, 3), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 4), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 4), true)), 

                ((new Vector2Int(4, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 5), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(4, 6), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 4), false), (new Vector2Int(5, 5), true)), 
                ((new Vector2Int(6, 5), false), (new Vector2Int(5, 5), true)), 
            },
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForComplexStairs))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForComplexStairs(
        string scenario,
        PathfindingSize pathfindingSize,
        (Vector2Int, Vector2Int, Team, bool, Area[], Area[])[] entities, 
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions,
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedNonConnectedPositionPairs,
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedConnectedPositionPairs)
    {
        foreach (var (pos, size, team, isOpened, ascendables, highGrounds) in entities)
        {
            SetupAddingEntityInstance(pos, size, team, false,  
                null,
                ascendables.Select(x => x.ToVectors()).ToList(),
                highGrounds.SelectMany(x => x.ToVectors()).ToHashSet(),
                isOpened);
        }

        var availablePoints = GetAvailablePointsFor(pathfindingSize);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);

        ExpectedPositionsShouldBeConnected(pathfindingSize, expectedNonConnectedPositionPairs, 
            expectedConnectedPositionPairs, scenario);
    }

    #endregion Complex Scenarios: 5. Complex Stairs

    #region Complex Scenarios: 6. Changes Over Time
    
    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForChangesOverTime()
    {
        yield return
        [
            "Forwards", 
            new PathfindingSize(1),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "B182",
                    AddedEntities = [32, 62, 64, 78, 93, 28],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[] { },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "N182",
                    AddedEntities = [],
                    RemovedEntities = [62],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[] { },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "Z182",
                    AddedEntities = [],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "AL182",
                    AddedEntities = [],
                    RemovedEntities = [78],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
            }
        ];
        
        yield return
        [
            "Forwards", 
            new PathfindingSize(2),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "B194",
                    AddedEntities = [32, 62, 64, 78, 93, 28],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(5, 2), new(5, 3), 
                        new(6, 2), new(6, 3),
                        
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), 
                        
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
                new()
                {
                    Scenario = "N194",
                    AddedEntities = [],
                    RemovedEntities = [62],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), 
                        
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
                new()
                {
                    Scenario = "Z194",
                    AddedEntities = [],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
                new()
                {
                    Scenario = "AL194",
                    AddedEntities = [],
                    RemovedEntities = [78],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
            }
        ];
        
        yield return
        [
            "Forwards",
            new PathfindingSize(3),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "B206",
                    AddedEntities = [32, 62, 64, 78, 93, 28],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 2), new(4, 2), new(5, 2), new(5, 3), new(2, 3), new(2, 4), 
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(4, 1), new(5, 1), new(6, 1), 
                        new(5, 2), new(5, 3), 
                        new(6, 2), new(6, 3),
                        
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "N206",
                    AddedEntities = [],
                    RemovedEntities = [62],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 2), new(4, 2), new(5, 2), new(5, 3), new(2, 3), new(2, 4), 
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "Z206",
                    AddedEntities = [],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "AL206",
                    AddedEntities = [],
                    RemovedEntities = [78],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
            }
        ];
        
        yield return
        [
            "Backwards", 
            new PathfindingSize(1),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "AL182",
                    AddedEntities = [93, 28, 64],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "Z182",
                    AddedEntities = [78],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "N182",
                    AddedEntities = [32],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[] { },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "B182",
                    AddedEntities = [62],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(9, 3), new(9, 4),
                        
                        new(2, 8), new(2, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[] { },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
            }
        ];
        
        yield return
        [
            "Backwards", 
            new PathfindingSize(2),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "AL194",
                    AddedEntities = [93, 28, 64],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "Z194",
                    AddedEntities = [78],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
                new()
                {
                    Scenario = "N194",
                    AddedEntities = [32],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), 
                        
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
                new()
                {
                    Scenario = "B194",
                    AddedEntities = [62],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(5, 2), new(5, 3), 
                        new(6, 2), new(6, 3),
                        
                        new(5, 3), new(6, 3), new(5, 4), new(5, 5), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(8, 2), new(8, 3), new(8, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(1, 7), new(2, 7), new(1, 8), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), 
                        
                        new(7, 8), new(8, 8), 
                    },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[]
                    {
                        new ((new Vector2Int(7, 6), false), (new Vector2Int(6, 7), false)), 
                    }
                }, 
            }
        ];
    
        
        yield return
        [
            "Backwards",
            new PathfindingSize(3),
            new GivenEntity[]
            {
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(3, 3),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(3, 3), new(4, 3), new(3, 4), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(4, 4), new Vector2Int(2, 1)), 
                    ],
                    Walkables =
                    [
                        new Area(new Vector2Int(3, 2), new Vector2Int(3, 1)), 
                        new Area(new Vector2Int(5, 3), new Vector2Int(1, 1)), 
                    ]
                }, 
                new()
                {
                    Id = 62,
                    PrimaryPosition = new Vector2Int(6, 2),
                    Size = new Vector2Int(1, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(6, 3),  
                        }, 
                        new Vector2Int[]
                        {
                            new(6, 2),  
                        }, 
                    ],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 64,
                    PrimaryPosition = new Vector2Int(6, 4),
                    Size = new Vector2Int(1, 3),
                    Ascendables = [],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(6, 4), new Vector2Int(1, 3)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 78,
                    PrimaryPosition = new Vector2Int(7, 8),
                    Size = new Vector2Int(3, 2),
                    Ascendables =
                    [
                        new Vector2Int[]
                        {
                            new(8, 8), new(8, 9), 
                        }, 
                        new Vector2Int[]
                        {
                            new(7, 8), new(7, 9), 
                        }, 
                    ],
                    HighGrounds =
                    [
                        new Area(new Vector2Int(9, 8), new Vector2Int(1, 2)), 
                    ],
                    Walkables = []
                }, 
                new()
                {
                    Id = 93,
                    PrimaryPosition = new Vector2Int(9, 3),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
                new()
                {
                    Id = 28,
                    PrimaryPosition = new Vector2Int(2, 8),
                    Size = new Vector2Int(1, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = []
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "AL206",
                    AddedEntities = [93, 28, 64],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "Z206",
                    AddedEntities = [78],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "N206",
                    AddedEntities = [32],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 2), new(4, 2), new(5, 2), new(5, 3), new(2, 3), new(2, 4), 
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
                new()
                {
                    Scenario = "B206",
                    AddedEntities = [62],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(3, 2), new(4, 2), new(5, 2), new(5, 3), new(2, 3), new(2, 4), 
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4),
                        
                        new(4, 1), new(5, 1), new(6, 1), 
                        new(5, 2), new(5, 3), 
                        new(6, 2), new(6, 3),
                        
                        new(4, 2), new(5, 2), new(6, 2), 
                        new(4, 3), new(5, 3), new(6, 3), 
                        new(4, 4), new(5, 4), 
                        new(4, 5), new(5, 5), 
                        new(4, 6), new(5, 6), 
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 6), new(6, 7), new(7, 7), 
                        new(7, 7), new(8, 7), new(9, 7), 
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                        
                        new(7, 1), new(7, 2), new(7, 3), new(7, 4), 
                        new(9, 3), new(9, 4),
                        
                        new(0, 6), new(1, 6), new(2, 6), 
                        new(0, 7), new(1, 7), new(2, 7), 
                        new(2, 8), new(2, 9), 
                        
                        new(7, 5), 
                    }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = new Vector2Int[]
                    {
                        new(3, 3), new(4, 3), 
                        new(3, 4), new(4, 4), new(5, 4), 
                        
                        new(6, 2), new(6, 3),
                        
                        new(6, 4), new(6, 5), new(6, 6), 
                        
                        new(7, 8), new(8, 8), new(9, 8), 
                        new(7, 9), new(8, 9), new(9, 9), 
                    },
                    ExpectedFreeHighGroundPositions = new Vector2Int[] { },
                    ExpectedNonConnectedPositionPairs = new ((Vector2Int, bool), (Vector2Int, bool))[] { }
                }, 
            }
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForChangesOverTime))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForChangesOverTime(
        string scenario,
        PathfindingSize pathfindingSize,
        GivenEntity[] entities,
        ChangeStep[] changeSteps)
    {
        var entitiesInScene = new Dictionary<int, Guid>();
        foreach (var changeStep in changeSteps)
        {
            entitiesInScene = UpdateEntitiesInScene(changeStep, entitiesInScene, entities);

            var rng = new Random();
            var randomizedIds = entitiesInScene.Keys.ToList().OrderBy(_ => rng.Next()).ToList();
            
            foreach (var id in randomizedIds)
            {
                var guid = entitiesInScene[id];
                _pathfinding.RemoveEntity(guid);
                var entity = entities.Single(x => x.Id == id);
                var newGuid = SetupAddingEntityInstance(entity.PrimaryPosition, entity.Size, Team.Default, 
                    false, 
                    entity.Walkables.SelectMany(x => x.ToVectors()).ToHashSet(),
                    entity.Ascendables.Select(x => x.AsEnumerable()).ToList(),
                    entity.HighGrounds.SelectMany(x => x.ToVectors()).ToHashSet());
                entitiesInScene[id] = newGuid;
                
                var availablePoints = GetAvailablePointsFor(pathfindingSize);

                ExpectedPositionsShouldNotBeContainedIn(availablePoints,
                    changeStep.ExpectedOccupiedLowGroundPositions, CheckElevation.LowGround, 
                    $"{scenario}-{changeStep.Scenario}");

                ExpectedPositionsShouldNotBeContainedIn(availablePoints,
                    changeStep.ExpectedOccupiedHighGroundPositions, CheckElevation.HighGround,
                    $"{scenario}-{changeStep.Scenario}");
                
                ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
                    changeStep.ExpectedFreeHighGroundPositions, $"{scenario}-{changeStep.Scenario}");

                ExpectedPositionsShouldBeConnected(pathfindingSize, changeStep.ExpectedNonConnectedPositionPairs, 
                    [], $"{scenario}-{changeStep.Scenario}");
            }
        }
    }
    
    #endregion Complex Scenarios: 6. Changes Over Time
    
    #region Complex Scenarios: 7. Entities on High Ground
    
    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForEntitiesOnHighGround()
    {
        yield return
        [
            "B218", // Scenario
            new PathfindingSize(1),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ],
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ],
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [],
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ],
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ],
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 6), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6),            new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
        ];
        
        yield return
        [
            "N218", // Scenario
            new PathfindingSize(1),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ],
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ],
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                                                            new(6, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                
                                                                       
                new(2, 7), new(3, 7),                                  new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
        ];

        yield return
        [
            "Z218", // Scenario
            new PathfindingSize(1),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 6),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(1, 7),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
                
                new(7, 6), new(8, 6), 
                
                new(1, 7), 
                
                new(7, 8), new(8, 8), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                                                            new(6, 7), new(7, 7), new(8, 7), new(9, 7),
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                
                                                                       
                new(2, 7), new(3, 7), 
                new(2, 8), new(3, 8), 
            },
        ];
        
        yield return
        [
            "AL218", // Scenario
            new PathfindingSize(1),
            new Team(2),
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ],
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ],
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [],
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ],
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ],
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 5), new(4, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), 
                new(2, 6), 
                new(2, 7), new(3, 7), 
                new(2, 8), new(3, 8), 
            },
        ];
        
        
        yield return
        [
            "B230", // Scenario
            new PathfindingSize(2),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(1, 2), new(1, 3), new(1, 4), new(1, 5), new(1, 6), new(1, 7), 
                new(4, 4), new(5, 5), new(6, 5), new(8, 6), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 2), 
                new(3, 3), 
                new(3, 4), 
                new(4, 5), 
                new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(3, 7), new(6, 7), new(8, 7), new(9, 7), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2),  
                new(2, 3), 
                new(2, 4), 
                new(2, 5), new(3, 5), 
                new(2, 6), 
                new(2, 7), new(7, 7),
                new(2, 8), new(3, 8), 
            },
        ];
        
        yield return
        [
            "N230", // Scenario
            new PathfindingSize(2),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(1, 2), new(1, 3), new(1, 4), new(1, 5), new(1, 6), new(1, 7), 
                new(4, 4), new(5, 5), new(6, 5), new(8, 6), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 2), 
                new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(3, 7), new(6, 7), new(8, 7), new(9, 7), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2),  
                new(2, 3), 
                new(2, 7), new(7, 7),
                new(2, 8), new(3, 8), 
            },
        ];

        yield return
        [
            "Z230", // Scenario
            new PathfindingSize(2),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 6),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(1, 7),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(1, 2), new(1, 3), new(1, 4), new(1, 5), new(1, 6), new(1, 7), 
                new(4, 4), new(5, 5), new(6, 5), new(8, 6), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
                
                new(7, 5), new(8, 5), 
                new(7, 6), new(8, 6), 
                
                new(0, 6), new(0, 7), 
                new(1, 7), 
                
                new(6, 8), 
                new(7, 8), new(8, 8), 
                
                new(4, 7), new(0, 8), new(1, 8), new(4, 8), new(5, 8), 
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 2), 
                new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7), new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2),  
                new(2, 3), 
            },
        ]; 
        
        yield return
        [
            "AL230", // Scenario
            new PathfindingSize(2),
            new Team(2),
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(1, 2), new(1, 3), new(1, 4), new(1, 5), new(1, 6), new(1, 7), 
                new(4, 4), new(5, 5), new(6, 5), new(7, 6), new(8, 6), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(3, 2), 
                new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(3, 7), new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
            },
            new Vector2Int[] // Free high ground
            {
                new(2, 2),  
                new(2, 3), 
                new(2, 7), 
                new(2, 8), new(3, 8), 
            },
        ];
        
        
        yield return
        [
            "B242", // Scenario
            new PathfindingSize(3),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(0, 1), new(1, 1), new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), 
                new(0, 3), new(1, 3), new(4, 3), 
                new(0, 4), new(1, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(0, 5), new(1, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(0, 6), new(1, 6), new(7, 6), 
                new(0, 7), new(1, 7), new(4, 7), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Free high ground
            {
            },
        ];
        
        yield return
        [
            "N242", // Scenario
            new PathfindingSize(3),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(0, 1), new(1, 1), new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), 
                new(0, 3), new(1, 3), new(4, 3), 
                new(0, 4), new(1, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(0, 5), new(1, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(0, 6), new(1, 6), new(7, 6), 
                new(0, 7), new(1, 7), new(4, 7), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Free high ground
            {
            },
        ];

        yield return
        [
            "Z242", // Scenario
            new PathfindingSize(3),
            Team.Default,
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 6),
                    new Vector2Int(2, 2),
                    true,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(1, 7),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(7, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(1, 1),
                    false,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(0, 1), new(1, 1), new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), 
                new(0, 3), new(1, 3), new(4, 3), 
                new(0, 4), new(1, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(0, 5), new(1, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(0, 6), new(1, 6), new(7, 6), 
                new(0, 7), new(1, 7), new(4, 7), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
                
                new(7, 4), 
                new(7, 6), new(8, 6), 
                
                new(1, 7), 
                
                new(7, 8), new(8, 8), 
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Free high ground
            {
            },
        ]; 
        
        yield return
        [
            "AL242", // Scenario
            new PathfindingSize(3),
            new Team(2),
            // Position, size, isOnHighGround, team, ascendables, high grounds
            new (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] 
            {
                (
                    new Vector2Int(2, 2),
                    new Vector2Int(2, 3),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 3), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 2), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ], 
                    true
                ),
                (
                    new Vector2Int(2, 5),
                    new Vector2Int(3, 2),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(2, 5), new Vector2Int(3, 2)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(2, 7),
                    new Vector2Int(2, 2),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(2, 7), new Vector2Int(2, 1)), 
                        new Area(new Vector2Int(2, 8), new Vector2Int(2, 1)), 
                    ],
                    [], 
                    true
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(2, 1),
                    false,
                    Team.Default, 
                    [],
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(2, 1)), 
                    ], 
                    null
                ),
                (
                    new Vector2Int(6, 7),
                    new Vector2Int(4, 1),
                    false,
                    Team.Default, 
                    [
                        new Area(new Vector2Int(7, 7), new Vector2Int(2, 1)), 
                    ],
                    [
                        new Area(new Vector2Int(6, 7), new Vector2Int(4, 1)), 
                    ], 
                    false
                ),
                
                (
                    new Vector2Int(3, 5),
                    new Vector2Int(2, 2),
                    true,
                    Team.Default, [], [], null
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 1),
                    true,
                    new Team(2), [], [], null
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(0, 1), new(1, 1), new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), 
                new(0, 3), new(1, 3), new(4, 3), 
                new(0, 4), new(1, 4), new(4, 4), new(5, 4), new(6, 4), 
                new(0, 5), new(1, 5), new(5, 5), new(6, 5), new(7, 5), 
                new(0, 6), new(1, 6), new(7, 6), 
                new(0, 7), new(1, 7), new(4, 7), new(5, 7), 
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            }.Concat(Vector2Collections.Size3BoundariesFor10X10).ToArray(),
            new Vector2Int[] // Occupation: high ground
            {
                new(2, 2), new(3, 2), 
                new(2, 3), new(3, 3), 
                new(2, 4), new(3, 4), 
                new(2, 5), new(3, 5), new(4, 5), 
                new(2, 6), new(3, 6), new(4, 6), new(5, 6), new(6, 6), 
                new(2, 7), new(3, 7),                       new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(2, 8), new(3, 8), 
            },
            new Vector2Int[] // Free high ground
            {
            },
        ]; 
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForEntitiesOnHighGround))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEntitiesOnHighGround(
        string scenario,
        PathfindingSize searchPathfindingSize,
        Team searchTeam,
        (Vector2Int, Vector2Int, bool, Team, Area[], Area[], bool?)[] entities, 
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
    {
        foreach (var (pos, size, isOnHighGround, team, ascendables, 
                     highGrounds, isOpened) in entities)
        {
            SetupAddingEntityInstance(pos, size, team, isOnHighGround, 
                null,
                ascendables.Select(x => x.ToVectors()).ToList(),
                highGrounds.SelectMany(x => x.ToVectors()).ToHashSet(), 
                isOpened);
        }

        var availablePoints = GetAvailablePointsFor(searchPathfindingSize, team: searchTeam);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);
    }
    
    #endregion Complex Scenarios: 7. Entities on High Ground

    #region Complex Scenarios: 8. Movement Near Terrain

    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForMovementNearTerrain()
    {
        yield return
        [
            "Forwards", 
            new PathfindingSize(1),
            new Vector2Int[]
            {
                new(0, 0), 
                new(0, 1), new(1, 1), 
                new(0, 2), new(1, 2), new(2, 2), 
                new(0, 3), new(1, 3), new(2, 3), 
                new(0, 4), new(1, 4), new(2, 4), 
                        
                new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                new(6, 4), new(6, 5), 
                        
                new(9, 6), new(2, 7), new(9, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
            },
            new GivenEntity[]
            {
                new()
                {
                    Id = 10,
                    PrimaryPosition = new Vector2Int(1, 0),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(1, 0), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(3, 2), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 55,
                    PrimaryPosition = new Vector2Int(5, 5),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(5, 5), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 85,
                    PrimaryPosition = new Vector2Int(8, 5),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(8, 5), new Vector2Int(1, 1)) ]
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "B254",
                    AddedEntities = [10],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "N254",
                    AddedEntities = [32],
                    RemovedEntities = [10],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "Z254",
                    AddedEntities = [55],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "AL254",
                    AddedEntities = [85],
                    RemovedEntities = [55],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
            }
        ];
        
        yield return
        [
            "Backwards", 
            new PathfindingSize(1),
            new Vector2Int[]
            {
                new(0, 0), 
                new(0, 1), new(1, 1), 
                new(0, 2), new(1, 2), new(2, 2), 
                new(0, 3), new(1, 3), new(2, 3), 
                new(0, 4), new(1, 4), new(2, 4), 
                        
                new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                new(6, 4), new(6, 5), 
                        
                new(9, 6), new(2, 7), new(9, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
            },
            new GivenEntity[]
            {
                new()
                {
                    Id = 10,
                    PrimaryPosition = new Vector2Int(1, 0),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(1, 0), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(3, 2), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 55,
                    PrimaryPosition = new Vector2Int(5, 5),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(5, 5), new Vector2Int(1, 1)) ]
                }, 
                new()
                {
                    Id = 85,
                    PrimaryPosition = new Vector2Int(8, 5),
                    Size = new Vector2Int(1, 1),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(8, 5), new Vector2Int(1, 1)) ]
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "AL254",
                    AddedEntities = [85],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "Z254",
                    AddedEntities = [55],
                    RemovedEntities = [85],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "N254",
                    AddedEntities = [32],
                    RemovedEntities = [55],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "B254",
                    AddedEntities = [10],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        
                        new(9, 9), 
                    },
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
            }
        ];
        
        yield return
        [
            "Forwards", 
            new PathfindingSize(2),
            new Vector2Int[]
            {
                new(0, 0), 
                new(0, 1), new(1, 1), 
                new(0, 2), new(1, 2), new(2, 2), 
                new(0, 3), new(1, 3), new(2, 3), 
                new(0, 4), new(1, 4), new(2, 4), 
                        
                new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                new(6, 4), new(6, 5), 
                        
                new(9, 6), new(2, 7), new(9, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
            },
            new GivenEntity[]
            {
                new()
                {
                    Id = 20,
                    PrimaryPosition = new Vector2Int(2, 0),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(2, 0), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(3, 2), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 45,
                    PrimaryPosition = new Vector2Int(4, 5),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(4, 5), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 74,
                    PrimaryPosition = new Vector2Int(7, 4),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(7, 4), new Vector2Int(2, 2)) ]
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "B266",
                    AddedEntities = [20],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "N266",
                    AddedEntities = [32],
                    RemovedEntities = [20],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "Z266",
                    AddedEntities = [45],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "AL266",
                    AddedEntities = [74],
                    RemovedEntities = [45],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
            }
        ];
        
        yield return
        [
            "Backwards", 
            new PathfindingSize(2),
            new Vector2Int[]
            {
                new(0, 0), 
                new(0, 1), new(1, 1), 
                new(0, 2), new(1, 2), new(2, 2), 
                new(0, 3), new(1, 3), new(2, 3), 
                new(0, 4), new(1, 4), new(2, 4), 
                        
                new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                new(6, 4), new(6, 5), 
                        
                new(9, 6), new(2, 7), new(9, 7), 
                new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
            },
            new GivenEntity[]
            {
                new()
                {
                    Id = 20,
                    PrimaryPosition = new Vector2Int(2, 0),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(2, 0), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 32,
                    PrimaryPosition = new Vector2Int(3, 2),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(3, 2), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 45,
                    PrimaryPosition = new Vector2Int(4, 5),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(4, 5), new Vector2Int(2, 2)) ]
                }, 
                new()
                {
                    Id = 74,
                    PrimaryPosition = new Vector2Int(7, 4),
                    Size = new Vector2Int(2, 2),
                    Ascendables = [],
                    HighGrounds = [],
                    Walkables = [ new Area(new Vector2Int(7, 4), new Vector2Int(2, 2)) ]
                }, 
            },
            new ChangeStep[]
            {
                new()
                {
                    Scenario = "AL266",
                    AddedEntities = [74],
                    RemovedEntities = [],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "Z266",
                    AddedEntities = [45],
                    RemovedEntities = [74],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "N266",
                    AddedEntities = [32],
                    RemovedEntities = [45],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
                new()
                {
                    Scenario = "B266",
                    AddedEntities = [20],
                    RemovedEntities = [32],
                    ExpectedOccupiedLowGroundPositions = new Vector2Int[]
                    {
                        new(0, 0), 
                        new(0, 1), new(1, 1), 
                        new(0, 2), new(1, 2), new(2, 2), 
                        new(0, 3), new(1, 3), new(2, 3), 
                        new(0, 4), new(1, 4), new(2, 4), 
                        new(1, 0), new(2, 1), 
                        
                        new(5, 0), new(5, 1), new(5, 2), new(5, 3), new(5, 4), 
                        new(6, 4), new(6, 5), 
                        new(4, 0), new(4, 1), new(4, 2), new(4, 3), new(4, 4), 
                        new(6, 3), new(5, 5), 
                        
                        new(9, 6), new(2, 7), new(9, 7), 
                        new(2, 8), new(3, 8), new(4, 8), new(5, 8), new(6, 8), 
                        new(7, 8), new(8, 8), new(9, 8), new(7, 9), new(8, 9), 
                        new(8, 5), new(1, 6), new(2, 6), new(8, 6), new(1, 8), 
                        new(1, 7), new(3, 7), new(4, 7), new(5, 7), new(6, 7), new(7, 7), new(8, 7), 
                    }.Concat(Vector2Collections.Size2BoundariesFor10X10).ToArray(),
                    ExpectedOccupiedHighGroundPositions = [],
                    ExpectedFreeHighGroundPositions = [],
                    ExpectedNonConnectedPositionPairs = []
                }, 
            }
        ];
    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForMovementNearTerrain))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForMovementNearTerrain(
        string scenario,
        PathfindingSize pathfindingSize,
        Vector2Int[] mountainTerrains, 
        GivenEntity[] entities,
        ChangeStep[] changeSteps)
    {
        _pathfinding = new Pathfinding();
        var initialPositionsAndTerrainIndexes = IterateVector2Int
            .Positions(_config.MapSize)
            .Select(position => (position, mountainTerrains.Contains(position) 
                ? new Terrain(1) 
                : new Terrain(0)))
            .ToList();
        _pathfinding.Initialize(initialPositionsAndTerrainIndexes, _config);
        _pathfinding.FinishedInitializing += OnPathfindingInitialized;
        _pathfindingInitialized = false;
        while (_pathfindingInitialized is false)
        {
            _pathfinding.IterateInitialization(0.01f);
        }
        
        var entitiesInScene = new Dictionary<int, Guid>();
        foreach (var changeStep in changeSteps)
        {
            entitiesInScene = UpdateEntitiesInScene(changeStep, entitiesInScene, entities);

            var rng = new Random();
            var randomizedIds = entitiesInScene.Keys.ToList().OrderBy(_ => rng.Next()).ToList();
            
            foreach (var id in randomizedIds)
            {
                var guid = entitiesInScene[id];
                _pathfinding.RemoveEntity(guid);
                var entity = entities.Single(x => x.Id == id);
                var newGuid = SetupAddingEntityInstance(entity.PrimaryPosition, entity.Size, Team.Default, 
                    false, 
                    entity.Walkables.SelectMany(x => x.ToVectors()).ToHashSet(),
                    entity.Ascendables.Select(x => x.AsEnumerable()).ToList(),
                    entity.HighGrounds.SelectMany(x => x.ToVectors()).ToHashSet());
                entitiesInScene[id] = newGuid;
                
                var availablePoints = GetAvailablePointsFor(pathfindingSize, from: new Vector2Int(3, 5));

                ExpectedPositionsShouldNotBeContainedIn(availablePoints,
                    changeStep.ExpectedOccupiedLowGroundPositions, CheckElevation.LowGround, 
                    $"{scenario}-{changeStep.Scenario}");

                ExpectedPositionsShouldNotBeContainedIn(availablePoints,
                    changeStep.ExpectedOccupiedHighGroundPositions, CheckElevation.HighGround,
                    $"{scenario}-{changeStep.Scenario}");
                
                ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
                    changeStep.ExpectedFreeHighGroundPositions, $"{scenario}-{changeStep.Scenario}");

                ExpectedPositionsShouldBeConnected(pathfindingSize, changeStep.ExpectedNonConnectedPositionPairs, 
                    [], $"{scenario}-{changeStep.Scenario}");
            }
        }
    }

    #endregion Complex Scenarios: 8. Movement Near Terrain

    #region Complex Scenarios: 9. Jumping Up And Down

    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForEntitiesJumpingUpAndDown()
    {
        // Up: inf; Down: inf
        yield return
        [
            "B290", // Scenario
            new PathfindingSize(1),
            int.MaxValue, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            { },
        ];
        
        yield return
        [
            "B302", // Scenario
            new PathfindingSize(2),
            int.MaxValue, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 0), new(3, 1), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            { },
        ];
        
        yield return
        [
            "B314", // Scenario
            new PathfindingSize(3),
            int.MaxValue, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 0), new(3, 0), 
                new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), new(2, 2), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            { },
        ];
        
        // Up: 10; Down: inf
        yield return
        [
            "N290", // Scenario
            new PathfindingSize(1),
            10, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
            },
        ];
        // Up: 10; Down: 250
        yield return
        [
            "Z290", // Scenario
            new PathfindingSize(1),
            10, 250, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            { },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
        ];    }

    [Theory]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForEntitiesJumpingUpAndDown))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEntitiesJumpingUpAndDown(
        string scenario,
        PathfindingSize searchPathfindingSize,
        int jumpUpCost,
        int jumpDownCost,
        (Vector2Int, Vector2Int, Area[])[] entities, 
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
    {
        foreach (var (pos, size, highGrounds) in entities)
        {
            SetupAddingEntityInstance(pos, size, Team.Default, false, 
                null, null,
                highGrounds.SelectMany(x => x.ToVectors()).ToHashSet());
        }

        var connector = new LowHighGroundConnector(jumpUpCost, jumpDownCost);
        var availablePoints = GetAvailablePointsFor(searchPathfindingSize, connector, Team.Default, 
            null, new Vector2Int(1, 1));
        
        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedLowGroundPositions, CheckElevation.LowGround,
            scenario);

        ExpectedPositionsShouldNotBeContainedIn(availablePoints,
            expectedOccupiedHighGroundPositions, CheckElevation.HighGround,
            scenario);
        
        ExpectedHighGroundPositionsShouldBeAccessibleIn(availablePoints, 
            expectedFreeHighGroundPositions, scenario);
    }

    // Larger entities climbing: in these scenarios a footprint may not cover both levels, so the high ground is only
    // reached by a jump from a footprint fully on the low ground to one fully on the high ground. The graphs have no
    // such connections, so larger entities can't climb.
    public static IEnumerable<object[]> GetExpectedOccupationAndHighGroundForLargerEntitiesJumpingUpAndDown()
    {
        yield return
        [
            "N302", // Scenario
            new PathfindingSize(2),
            10, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 0), new(3, 1), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 0), 
                new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), new(5, 0),
                new(4, 1), new(5, 1),
                new(0, 4),
            },
        ];
        
        yield return
        [
            "N314", // Scenario
            new PathfindingSize(3),
            10, int.MaxValue, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 0), new(3, 0), 
                new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), new(2, 2), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(7, 0), new(8, 0), new(9, 0), 
                new(7, 1), new(8, 1), new(9, 1), 
                new(7, 2), new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), 
            },
        ];
        
        yield return
        [
            "Z302", // Scenario
            new PathfindingSize(2),
            10, 250, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(3, 0), new(3, 1), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(9, 0), 
                new(9, 1), 
                new(9, 2), 
                new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(4, 5), 
                new(4, 6), 
                new(4, 7), 
                new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(6, 0), 
                new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), new(5, 0),
                new(4, 1), new(5, 1),
                new(0, 4),
            },
        ];
        
        yield return
        [
            "Z314", // Scenario
            new PathfindingSize(3),
            10, 250, // Jump up-down costs
            // Entities: position, size, high grounds
            new (Vector2Int, Vector2Int, Area[])[] 
            {
                (
                    new Vector2Int(4, 0),
                    new Vector2Int(3, 3),
                    [
                        new Area(new Vector2Int(4, 0), new Vector2Int(3, 3)), 
                    ]
                ),
                (
                    new Vector2Int(4, 3),
                    new Vector2Int(1, 2),
                    [
                        new Area(new Vector2Int(4, 3), new Vector2Int(1, 2)), 
                    ]
                ),
                (
                    new Vector2Int(0, 4),
                    new Vector2Int(2, 2),
                    [
                        new Area(new Vector2Int(0, 4), new Vector2Int(2, 2)), 
                    ]
                ),
                (
                    new Vector2Int(2, 4),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(2, 4), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 5),
                    new Vector2Int(5, 1),
                    [
                        new Area(new Vector2Int(5, 5), new Vector2Int(5, 1)), 
                    ]
                ),
                (
                    new Vector2Int(5, 6),
                    new Vector2Int(1, 4),
                    [
                        new Area(new Vector2Int(5, 6), new Vector2Int(1, 4)), 
                    ]
                ),
                (
                    new Vector2Int(8, 8),
                    new Vector2Int(2, 1),
                    [
                        new Area(new Vector2Int(8, 8), new Vector2Int(2, 1)), 
                    ]
                ),
                (
                    new Vector2Int(8, 9),
                    new Vector2Int(1, 1),
                    [
                        new Area(new Vector2Int(8, 9), new Vector2Int(1, 1)), 
                    ]
                ),
            },

            // Expected:
            new Vector2Int[] // Occupation: low ground
            {
                new(2, 0), new(3, 0), 
                new(2, 1), new(3, 1), 
                new(0, 2), new(1, 2), new(2, 2), new(3, 2), 
                new(0, 3), new(1, 3), new(2, 3), new(3, 3), 
                
                new(8, 0), new(9, 0), 
                new(8, 1), new(9, 1), 
                new(8, 2), new(9, 2), 
                new(5, 3), new(6, 3), new(7, 3), new(8, 3), new(9, 3), 
                new(5, 4), new(6, 4), new(7, 4), new(8, 4), new(9, 4), 
                
                new(2, 5), new(3, 5), new(4, 5), 
                new(0, 6), new(1, 6), new(2, 6), new(3, 6), new(4, 6), 
                new(0, 7), new(1, 7), new(2, 7), new(3, 7), new(4, 7), 
                new(0, 8), new(1, 8), new(2, 8), new(3, 8), new(4, 8), 
                new(0, 9), new(1, 9), new(2, 9), new(3, 9), new(4, 9), 
                
                new(6, 6), new(7, 6), new(8, 6), new(9, 6), 
                new(6, 7), new(7, 7), new(8, 7), new(9, 7), 
                new(6, 8), new(7, 8), 
                new(6, 9), new(7, 9), 
                
                new(9, 9), 
                
                // From high ground
                new(4, 0), new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Occupation: high ground
            {
                new(5, 0), new(6, 0), 
                new(4, 1), new(5, 1), new(6, 1), 
                new(4, 2), new(5, 2), new(6, 2), 
                new(4, 3), 
                new(0, 4), new(1, 4), new(2, 4), new(3, 4), new(4, 4),
                new(0, 5), new(1, 5), 
                
                new(5, 5), new(6, 5), new(7, 5), new(8, 5), new(9, 5), 
                new(5, 6), new(5, 7), new(5, 8), new(5, 9), 
                
                new(8, 8), new(9, 8), new(8, 9), 
            },
            new Vector2Int[] // Free high ground
            {
                new(4, 0), 
            },
        ];
    }

    [Theory(Skip = "Larger entities can't climb: the graphs have no jump connections")]
    [MemberData(nameof(GetExpectedOccupationAndHighGroundForLargerEntitiesJumpingUpAndDown))]
    public void Pathfinding_ShouldCalculateHighGroundAndOccupation_ForLargerEntitiesJumpingUpAndDown(
        string scenario,
        PathfindingSize searchPathfindingSize,
        int jumpUpCost,
        int jumpDownCost,
        (Vector2Int, Vector2Int, Area[])[] entities, 
        Vector2Int[] expectedOccupiedLowGroundPositions,
        Vector2Int[] expectedOccupiedHighGroundPositions,
        Vector2Int[] expectedFreeHighGroundPositions)
        => Pathfinding_ShouldCalculateHighGroundAndOccupation_ForEntitiesJumpingUpAndDown(scenario, 
            searchPathfindingSize, jumpUpCost, jumpDownCost, entities, expectedOccupiedLowGroundPositions,
            expectedOccupiedHighGroundPositions, expectedFreeHighGroundPositions);

    #endregion Complex Scenarios: 9. Jumping Up And Down
    
    #region Complex Scenarios: 10. Larger Footprints Partly On High Ground

    // Rows 3-5 of the sheet's scenario 10 (legend above; _ is an empty tile):
    //     A: setup     A: size 2    B: setup     B: size 1, team 2  C: setup     C: ally on the top
    //     0123456789   0123456789   0123456789   0123456789         0123456789   0123456789
    //   3 __________   __________   ___xx_____   __________         __________   __________
    //   4 ____/xx___   ____Xxx___   ___x/_____   ____X_____         ____/_____   ____X_____
    //   5 _____xx___   _____xx___   __________   __________         __________   __________

    private Guid Outpost(Vector2Int at, Team? team = null) => SetupAddingEntityInstance(at, Vector2Int.One, team, 
        false, ascendablePositions: [new[] { at }], highGroundPositions: [at]);

    private bool HighGroundIsAvailable(Vector2Int at, PathfindingSize size, Team? team = null) 
        => GetAvailablePointsFor(size, team: team).Any(point => point.IsHighGround && point.Position.Equals(at));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pathfinding_ShouldNotOfferHighGround_WhereALargerFootprintCoversAStructureWithoutHighGround(
        bool outpostFirst)
    {
        var outpost = new Vector2Int(4, 4);
        if (outpostFirst)
        {
            Outpost(outpost);
            HighGroundIsAvailable(outpost, 2).Should().BeTrue("a 2x2 unit may stand partly on the outpost");
        }

        SetupAddingEntityInstance(new Vector2Int(5, 4), new Vector2Int(2, 2)); // no high ground
        if (outpostFirst is false)
            Outpost(outpost);

        HighGroundIsAvailable(outpost, 2).Should()
            .BeFalse("its tiles at (5, 4) and (5, 5) would be inside the structure next to the outpost");
        HighGroundIsAvailable(outpost, 1).Should().BeTrue("a 1x1 unit fits on the outpost");
    }

    [Fact]
    public void Pathfinding_ShouldNotOfferHighGround_WhereALowGroundUnitPartlyStandsOnIt()
    {
        var outpost = new Vector2Int(4, 4);
        var owner = new Team(2);
        Outpost(outpost, owner);
        HighGroundIsAvailable(outpost, 1, owner).Should().BeTrue("its owner climbs it");

        SetupAddingEntityInstance(new Vector2Int(3, 3), new Vector2Int(2, 2), Team.Default, false);

        HighGroundIsAvailable(outpost, 1, owner).Should().BeFalse("the enemy unit partly stands on it");
    }

    [Fact]
    public void CanStandOn_ShouldLetALargerUnitStandPartlyOnAnAscendableTop_UnlessAnAllyStandsThere()
    {
        var outpost = new Vector2Int(4, 4);
        Outpost(outpost);
        var nextToIt = LowGroundPoint(new Vector2Int(3, 3), 2);

        _pathfinding.CanStandOn(nextToIt, LowHighGroundConnector.Default, Team.Default, 2).Should()
            .BeTrue("its tile at (4, 4) stands on the outpost's ascendable top");

        SetupAddingEntityInstance(outpost, Vector2Int.One, Team.Default, isOnHighGround: true);

        GetAvailablePointsFor(2).Should().Contain(point => point.Id == nextToIt.Id, "it can pass through its ally");
        _pathfinding.CanStandOn(nextToIt, LowHighGroundConnector.Default, Team.Default, 2).Should().BeFalse("its ally stands on the outpost");
    }

    [Fact]
    public void CanStandOn_ShouldNotBeBlocked_ByTheStandingEntityItself()
    {
        var unit = SetupAddingEntityInstance(new Vector2Int(3, 3), new Vector2Int(2, 2), Team.Default, false);
        var itsPoint = LowGroundPoint(new Vector2Int(3, 3), 2);

        _pathfinding.CanStandOn(itsPoint, LowHighGroundConnector.Default, Team.Default, 2).Should().BeFalse();
        _pathfinding.CanStandOn(itsPoint, LowHighGroundConnector.Default, Team.Default, 2, unit).Should().BeTrue();
    }

    private Point LowGroundPoint(Vector2Int at, PathfindingSize size) => _pathfinding.GetPointAt(at, false, size)!;

    // Scenario 10 D: a rampart of high ground at (1, 3) and (2, 3) with an enemy (team 2) on (2, 3), a one-step
    // ascendable at (3, 3):
    //   0123456
    // 2 ___uu__   u: a 2x2 unit on the low ground at (3, 2), one tile on the step
    // 3 _oX/u__

    private Point Rampart()
    {
        SetupAddingEntityInstance(new Vector2Int(1, 3), new Vector2Int(2, 1), Team.Default, false,
            highGroundPositions: [new Vector2Int(1, 3), new Vector2Int(2, 3)]);
        Outpost(new Vector2Int(3, 3));
        SetupAddingEntityInstance(new Vector2Int(2, 3), Vector2Int.One, new Team(2), isOnHighGround: true);
        return _pathfinding.GetPointAt(new Vector2Int(2, 3), true, 1)!;
    }

    private static bool Reaches(IEnumerable<Point> inReach, Vector2Int at, bool isHighGround) 
        => inReach.Any(point => point.Position.Equals(at) && point.IsHighGround == isHighGround);

    [Fact]
    public void GetPointsInReach_ShouldReachBothLevels_FromAnAscendableStep_WhateverStandsThere()
    {
        Rampart();
        var onTheStep = _pathfinding.GetPointAt(new Vector2Int(3, 3), true, 1)!;

        var inReach = _pathfinding.GetPointsInReach(onTheStep, LowHighGroundConnector.Default, Team.Default, 1, 1).ToList();

        Reaches(inReach, new Vector2Int(2, 3), true).Should()
            .BeTrue("the enemy's high ground is connected to the step");
        Reaches(inReach, new Vector2Int(4, 3), false).Should().BeTrue("the step is connected to the low ground");
        Reaches(inReach, new Vector2Int(1, 3), true).Should().BeFalse("two steps away");
        Reaches(inReach, new Vector2Int(3, 3), true).Should().BeFalse("its own point");
    }

    [Fact]
    public void GetPointsInReach_ShouldNotReachTheLowGround_FromHighGroundWithoutAPathDown()
    {
        Rampart();
        var onTheRampart = _pathfinding.GetPointAt(new Vector2Int(1, 3), true, 1)!;

        var inReach = _pathfinding.GetPointsInReach(onTheRampart, LowHighGroundConnector.Default, Team.Default, 1, 1).ToList();

        inReach.Should().NotContain(point => point.IsLowGround, "the rampart has no path down");
        Reaches(inReach, new Vector2Int(2, 3), true).Should().BeTrue("the high ground next to it");
    }

    [Fact]
    public void GetPointsInReach_ShouldGoOnOnlyThroughPassablePoints()
    {
        var from = LowGroundPoint(new Vector2Int(0, 5), 1);
        Reaches(_pathfinding.GetPointsInReach(from, LowHighGroundConnector.Default, Team.Default, 1, 2), new Vector2Int(2, 5), false).Should()
            .BeTrue("two steps on open ground");

        SetupAddingEntityInstance(new Vector2Int(1, 4), new Vector2Int(1, 3), Team.Default, false);
        var inReach = _pathfinding.GetPointsInReach(from, LowHighGroundConnector.Default, Team.Default, 1, 2).ToList();

        Reaches(inReach, new Vector2Int(1, 5), false).Should().BeTrue("the wall next to it");
        Reaches(inReach, new Vector2Int(2, 5), false).Should().BeFalse("behind the wall");
    }

    [Fact]
    public void GetPointsInReach_ShouldReachFromEachTileOfALargerFootprint()
    {
        Rampart();

        var fromTheLowGround = _pathfinding.GetPointsInReach(LowGroundPoint(new Vector2Int(3, 2), 2), 
            LowHighGroundConnector.Default, Team.Default, 2, 1).ToList();
        var fromNextToTheRampart = _pathfinding.GetPointsInReach(LowGroundPoint(new Vector2Int(2, 1), 2), 
            LowHighGroundConnector.Default, Team.Default, 2, 1).ToList();

        Reaches(fromTheLowGround, new Vector2Int(2, 3), true).Should().BeTrue("its tile on the step reaches it");
        Reaches(fromTheLowGround, new Vector2Int(5, 2), false).Should().BeTrue();
        Reaches(fromNextToTheRampart, new Vector2Int(2, 3), true).Should()
            .BeFalse("on the low ground only, next to a high ground without a path up");
    }

    [Fact]
    public void GetPointsInReach_ShouldNotReachUpAClosedAscendable_ForItsEnemies()
    {
        Rampart();
        var enemyNextToTheStep = LowGroundPoint(new Vector2Int(4, 3), 1);

        _pathfinding.GetPointsInReach(enemyNextToTheStep, LowHighGroundConnector.Default, new Team(2), 1, 1).Should()
            .NotContain(point => point.IsHighGround, "the step is closed for team 2");
        _pathfinding.GetPointsInReach(enemyNextToTheStep, LowHighGroundConnector.Default, Team.Default, 1, 1).Should()
            .Contain(point => point.IsHighGround && point.Position.Equals(new Vector2Int(3, 3)));
    }

    private static readonly LowHighGroundConnector ClimbsUp = new(10, int.MaxValue);
    private static readonly LowHighGroundConnector ClimbsUpAndDown = new(10, 250);

    [Fact]
    public void GetPointsInReach_ShouldReachTheLevelAClimberCanClimbTo()
    {
        Rampart();
        var belowTheRampart = LowGroundPoint(new Vector2Int(1, 2), 1);
        var onTheRampart = _pathfinding.GetPointAt(new Vector2Int(1, 3), true, 1)!;

        Reaches(_pathfinding.GetPointsInReach(belowTheRampart, ClimbsUp, Team.Default, 1, 1), 
            new Vector2Int(1, 3), true).Should().BeTrue("it climbs up");
        _pathfinding.GetPointsInReach(onTheRampart, ClimbsUp, Team.Default, 1, 1).Should()
            .NotContain(point => point.IsLowGround, "it doesn't climb down");
        Reaches(_pathfinding.GetPointsInReach(onTheRampart, ClimbsUpAndDown, Team.Default, 1, 1), 
            new Vector2Int(1, 2), false).Should().BeTrue("it climbs down");
    }

    [Fact]
    public void Pathfinding_ShouldLetAClimberOnTheHighGroundAnEnemyBlocksTheOnlyPathTo()
    {
        Rampart();
        var onTheRampart = _pathfinding.GetPointAt(new Vector2Int(1, 3), true, 1, ClimbsUp)!;

        HighGroundIsAvailable(new Vector2Int(1, 3), 1).Should().BeFalse("the enemy stands on the way up");
        GetAvailablePointsFor(1, ClimbsUp).Should().Contain(point => point.Id == onTheRampart.Id);
        _pathfinding.CanStandOn(onTheRampart, ClimbsUp, Team.Default, 1).Should().BeTrue();
        _pathfinding.FindPath(onTheRampart, ClimbsUp, Team.Default, 1).Last().Should().Be(onTheRampart);
    }

    #endregion Complex Scenarios: 10. Larger Footprints Partly On High Ground

    #region Complex Scenarios: 11. Followers

    // The sheet's scenario 11 (legend above; _ is an empty tile, M the mover, F its follower (leash 1 unless said
    // otherwise), a an ally of theirs, * where the mover goes, < the mover's path where it is given):
    //     A: slack          B: taut           C: detour         D: cornered
    //     0123456789        0123456789        0123456789        0123456789
    //   4 __*FM_____      2 _FM__*____      5 _FM_a*____      0 M_________
    //   5 __<<<_____        leash 2 and 0:                    1 F_________
    //                       to (6, 2), F                      8 ________aa
    //                       from (2, 2) for 0                 9 ________a*
    //
    //     E: passing F      F: up a step      G: cut off, up    H: cut off, down
    //     0123456789        0123456789        0123456789        0123456789
    //   4 __*FM_____      3 _o*/_MF___      4 ___FM*____      4 ____FM*___
    //     M passes F, and                     M and * on high   F on high ground
    //     stops on it only                    ground (o)        (o)
    //     having dragged
    //     it away

    private (Guid Mover, Follower Follower) MoverAndFollower(Vector2Int moverAt, Vector2Int followerAt,
        int leash = 1, bool moverOnHighGround = false, bool followerOnHighGround = false)
    {
        var mover = UnitAt(moverAt, isOnHighGround: moverOnHighGround);
        var follower = UnitAt(followerAt, isOnHighGround: followerOnHighGround);
        var point = _pathfinding.GetPointAt(followerAt, followerOnHighGround, 1)!;
        return (mover, new Follower(follower, mover, point, 1, leash));
    }

    private Guid UnitAt(Vector2Int at, Team? team = null, bool isOnHighGround = false)
    {
        var id = Guid.NewGuid();
        var unitTeam = team ?? Team.Default;
        _pathfinding.AddOrUpdateEntity(new PathfindingEntity(id, at, Vector2Int.One, unitTeam, isOnHighGround,
            (_, forTeam) => unitTeam.IsAllyTo(forTeam), (_, _, _) => false, (_, _) => false));
        _pathfinding.UpdateAround(id);
        return id;
    }

    private List<Point> AvailableWith(Follower? follower, Vector2Int from, bool fromHighGround = false,
        float range = SearchRange)
    {
        _pathfinding.ClearCache();
        return _pathfinding.GetAvailablePoints(from, range, fromHighGround, LowHighGroundConnector.Default,
            Team.Default, 1, follower: follower).ToList();
    }

    private (List<Point> Path, IList<Point> FollowerPoints) MoveWith(Follower follower, Vector2Int from,
        Vector2Int to, bool fromHighGround = false, bool toHighGround = false)
    {
        AvailableWith(follower, from, fromHighGround);
        var path = _pathfinding.FindPath(_pathfinding.GetPointAt(to, toHighGround, 1)!,
            LowHighGroundConnector.Default, Team.Default, 1, follower).ToList();
        return (path, _pathfinding.GetFollowerPoints(path, 1, follower, LowHighGroundConnector.Default,
            Team.Default));
    }

    private static Vector2Int[] Positions(IEnumerable<Point> points) => points.Select(x => x.Position).ToArray();

    private static bool Contains(IEnumerable<Point> points, Vector2Int at, bool isHighGround = false)
        => points.Any(point => point.Position.Equals(at) && point.IsHighGround == isHighGround);

    [Fact]
    public void Follower_ShouldStay_WhileItsSourceCirclesIt()
    {
        var (_, follower) = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));
        var circle = new[] { new Vector2Int(4, 4), new Vector2Int(4, 5), new Vector2Int(3, 5), new Vector2Int(2, 5),
                new Vector2Int(2, 4) }
            .Select(position => LowGroundPoint(position, 1)).ToList();

        var followerPoints = _pathfinding.GetFollowerPoints(circle, 1, follower, LowHighGroundConnector.Default,
            Team.Default);

        Positions(followerPoints).Should().Equal(Enumerable.Repeat(new Vector2Int(3, 4), 5));
    }

    [Fact]
    public void Follower_ShouldMoveOntoThePointItsSourceLeft_WhenOutOfItsLeash()
    {
        var (_, follower) = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(1, 2));

        var (path, followerPoints) = MoveWith(follower, new Vector2Int(2, 2), new Vector2Int(5, 2));

        Positions(path).Should().Equal(new Vector2Int(2, 2), new Vector2Int(3, 2), new Vector2Int(4, 2),
            new Vector2Int(5, 2));
        Positions(followerPoints).Should().Equal(new Vector2Int(1, 2), new Vector2Int(2, 2), new Vector2Int(3, 2),
            new Vector2Int(4, 2));
    }

    [Theory]
    [InlineData(2, new[] { 1, 1, 3, 3, 5 })]
    [InlineData(0, new[] { 2, 3, 4, 5, 6 })]
    public void Follower_ShouldFollowByItsLeash(int leash, int[] expectedFollowerXs)
    {
        var followerAt = new Vector2Int(leash == 0 ? 2 : 1, 2);
        var (_, follower) = MoverAndFollower(new Vector2Int(2, 2), followerAt, leash);

        var (path, followerPoints) = MoveWith(follower, new Vector2Int(2, 2), new Vector2Int(6, 2));

        path.Should().HaveCount(5, "with a leash of 0 the follower ends on its source");
        Positions(followerPoints).Should().Equal(expectedFollowerXs.Select(x => new Vector2Int(x, 2)));
    }

    [Fact]
    public void Pathfinding_ShouldTakeAPathLeavingTheFollowerWhereItCanStand_WhereTheShortestDoesNot()
    {
        var (_, follower) = MoverAndFollower(new Vector2Int(2, 5), new Vector2Int(1, 5));
        UnitAt(new Vector2Int(4, 5));
        var target = LowGroundPoint(new Vector2Int(5, 5), 1);

        AvailableWith(null, new Vector2Int(2, 5));
        var shortest = _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1).ToList();
        var (path, followerPoints) = MoveWith(follower, new Vector2Int(2, 5), new Vector2Int(5, 5));

        Positions(shortest)[^2].Should().Be(new Vector2Int(4, 5), "the shortest path passes the ally");
        path.Last().Should().Be(target);
        followerPoints.Last().Position.Should().NotBe(new Vector2Int(4, 5), "the follower can't stand on the ally");
        _pathfinding.CanStandOn(followerPoints.Last(), LowHighGroundConnector.Default, Team.Default, 1,
            [follower.Id, follower.SourceId]).Should().BeTrue();
    }

    [Fact]
    public void Pathfinding_ShouldNotOfferAPoint_WhereEveryPathLeavesTheFollowerWhereItCantStand()
    {
        var (_, follower) = MoverAndFollower(_startingPoint, new Vector2Int(0, 1));
        UnitAt(new Vector2Int(8, 8));
        UnitAt(new Vector2Int(9, 8));
        UnitAt(new Vector2Int(8, 9));
        var corner = new Vector2Int(9, 9);

        Contains(AvailableWith(null, _startingPoint), corner).Should().BeTrue("it passes its allies");
        Contains(AvailableWith(follower, _startingPoint), corner).Should()
            .BeFalse("the follower would end on one of the allies");
        _pathfinding.FindPath(LowGroundPoint(corner, 1), LowHighGroundConnector.Default, Team.Default, 1, follower)
            .Should().BeEmpty();
    }

    [Fact]
    public void Pathfinding_ShouldNotLetTheSourceStopOnItsFollower_OnlyPassIt()
    {
        var (mover, follower) = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4));
        var followerPoint = LowGroundPoint(new Vector2Int(3, 4), 1);

        var nearby = AvailableWith(follower, new Vector2Int(4, 4), range: 1.5f);
        var (path, followerPoints) = MoveWith(follower, new Vector2Int(4, 4), new Vector2Int(3, 4));
        var (pastIt, _) = MoveWith(follower, new Vector2Int(4, 4), new Vector2Int(2, 4));

        Contains(nearby, new Vector2Int(3, 4)).Should().BeFalse("the follower would stay there");
        Contains(nearby, new Vector2Int(5, 4)).Should().BeTrue();
        path.Last().Position.Should().Be(new Vector2Int(3, 4), "a longer path drags the follower away first");
        followerPoints.Last().Position.Should().NotBe(new Vector2Int(3, 4));
        Positions(pastIt).Should().Equal(new Vector2Int(4, 4), new Vector2Int(3, 4), new Vector2Int(2, 4));
        _pathfinding.CanStandOn(followerPoint, LowHighGroundConnector.Default, Team.Default, 1, mover).Should()
            .BeFalse("the follower stands there before it is dragged away");
        _pathfinding.CanStandOn(followerPoint, LowHighGroundConnector.Default, Team.Default, 1,
            [mover, follower.Id]).Should().BeTrue("not when it is ignored too");
    }

    [Fact]
    public void Follower_ShouldFollowUpAStep()
    {
        SetupAddingEntityInstance(new Vector2Int(1, 3), new Vector2Int(2, 1), Team.Default, false,
            highGroundPositions: [new Vector2Int(1, 3), new Vector2Int(2, 3)]);
        Outpost(new Vector2Int(3, 3));
        var (_, follower) = MoverAndFollower(new Vector2Int(5, 3), new Vector2Int(6, 3));

        var (path, followerPoints) = MoveWith(follower, new Vector2Int(5, 3), new Vector2Int(2, 3),
            toHighGround: true);

        Positions(path).Should().Equal(new Vector2Int(5, 3), new Vector2Int(4, 3), new Vector2Int(3, 3),
            new Vector2Int(2, 3));
        followerPoints.Last().Position.Should().Be(new Vector2Int(3, 3));
        followerPoints.Last().IsHighGround.Should().BeTrue("it ends on the step");
    }

    [Fact]
    public void Follower_ShouldJumpUp_WhenCutOffOnTheLowGround()
    {
        SetupAddingEntityInstance(new Vector2Int(4, 4), new Vector2Int(2, 1), Team.Default, false,
            highGroundPositions: [new Vector2Int(4, 4), new Vector2Int(5, 4)]);
        var (_, follower) = MoverAndFollower(new Vector2Int(4, 4), new Vector2Int(3, 4), moverOnHighGround: true);

        Contains(AvailableWith(follower, new Vector2Int(4, 4), true), new Vector2Int(5, 4), true).Should().BeTrue();
        var (path, followerPoints) = MoveWith(follower, new Vector2Int(4, 4), new Vector2Int(5, 4),
            fromHighGround: true, toHighGround: true);

        path.Select(x => (x.Position, x.IsHighGround)).Should()
            .Equal((new Vector2Int(4, 4), true), (new Vector2Int(5, 4), true));
        followerPoints.Select(x => (x.Position, x.IsHighGround)).Should()
            .Equal((new Vector2Int(3, 4), false), (new Vector2Int(4, 4), true));
    }

    [Fact]
    public void Follower_ShouldJumpDown_WhenCutOffOnTheHighGround()
    {
        SetupAddingEntityInstance(new Vector2Int(4, 4), Vector2Int.One, Team.Default, false,
            highGroundPositions: [new Vector2Int(4, 4)]);
        var (_, follower) = MoverAndFollower(new Vector2Int(5, 4), new Vector2Int(4, 4),
            followerOnHighGround: true);

        Contains(AvailableWith(follower, new Vector2Int(5, 4)), new Vector2Int(6, 4)).Should().BeTrue();
        var (path, followerPoints) = MoveWith(follower, new Vector2Int(5, 4), new Vector2Int(6, 4));

        path.Select(x => (x.Position, x.IsHighGround)).Should()
            .Equal((new Vector2Int(5, 4), false), (new Vector2Int(6, 4), false));
        followerPoints.Select(x => (x.Position, x.IsHighGround)).Should()
            .Equal((new Vector2Int(4, 4), true), (new Vector2Int(5, 4), false));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(4f)]
    public void Pathfinding_ShouldOfferTheSamePointsWithAFollower_WhereItCanAlwaysStand(float range)
    {
        var from = new Vector2Int(4, 4);
        var followerAt = new Vector2Int(3, 4);
        var (_, follower) = MoverAndFollower(from, followerAt);

        var withoutFollower = AvailableWith(null, from, range: range);
        var withFollower = AvailableWith(follower, from, range: range);

        withFollower.Where(x => x.Position != followerAt).Select(x => x.Id).Should()
            .BeEquivalentTo(withoutFollower.Where(x => x.Position != followerAt).Select(x => x.Id),
                "only the follower's own point depends on where it ends");
    }

    [Fact]
    public void FindPath_ShouldFindNothing_ForAFollowerTheSearchWasNotFor()
    {
        var (_, follower) = MoverAndFollower(new Vector2Int(2, 2), new Vector2Int(1, 2));
        AvailableWith(follower, new Vector2Int(2, 2));
        var target = LowGroundPoint(new Vector2Int(5, 2), 1);

        _pathfinding.GetAvailablePoints(new Vector2Int(2, 2), SearchRange, false, LowHighGroundConnector.Default,
            Team.Default, 1, true, follower with { Leash = 2 });

        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower).Should()
            .NotBeEmpty("a temporary search doesn't replace the last one");
        _pathfinding.FindPath(target, LowHighGroundConnector.Default, Team.Default, 1, follower with { Leash = 2 })
            .Should().BeEmpty();
    }

    #endregion Complex Scenarios: 11. Followers

    #region Helpers

    private List<Point> GetAvailablePointsFor(PathfindingSize pathfindingSize, LowHighGroundConnector? connector = null, 
        Team? team = null, bool? lookingFromHighGround = null, Vector2Int? from = null)
    {
        _pathfinding.ClearCache();
        var availablePoints = _pathfinding.GetAvailablePoints(
            from ?? _startingPoint,
            SearchRange,
            lookingFromHighGround ?? false,
            connector ?? LowHighGroundConnector.Default,
            team ?? Team.Default,
            pathfindingSize).ToList();
        return availablePoints;
    }

    private enum CheckElevation
    {
        Any,
        LowGround,
        HighGround
    }
    
    public class GivenEntity
    {
        public required int Id { get; init; }
        public required Vector2Int PrimaryPosition { get; init; }
        public required Vector2Int Size { get; init; }
        public required Vector2Int[][] Ascendables { get; init; } = [];
        public required Area[] HighGrounds { get; init; } = [];
        public required Area[] Walkables { get; init; } = [];
    }
    
    public class ChangeStep
    {
        public required string Scenario { get; init; }
        public required int[] AddedEntities { get; init; } = [];
        public required int[] RemovedEntities { get; init; } = [];
        public required Vector2Int[] ExpectedOccupiedLowGroundPositions { get; init; } = [];
        public required Vector2Int[] ExpectedOccupiedHighGroundPositions { get; init; } = [];
        public required Vector2Int[] ExpectedFreeHighGroundPositions { get; init; } = [];
        public required ((Vector2Int, bool), (Vector2Int, bool))[] ExpectedNonConnectedPositionPairs { get; init; } = [];
    }

    private void ExpectedPositionsShouldNotBeContainedIn(
        List<Point> availablePoints,
        Vector2Int[] expectedPositions,
        CheckElevation checkElevation,
        string scenario)
    {
        var foundUnfulfilledExpectedPositions = new HashSet<Vector2Int>();

        foreach (var position in IterateVector2Int.Positions(_config.MapSize))
        {
            if (expectedPositions.Contains(position))
            {
                if (checkElevation is CheckElevation.Any)
                {
                    var foundPositions = availablePoints
                        .Where(x => x.Position.Equals(position))
                        .Select(x => x.Position);
                    foreach (var pos in foundPositions)
                    {
                        foundUnfulfilledExpectedPositions.Add(pos);
                    }

                    continue;
                }

                if (checkElevation is CheckElevation.LowGround)
                {
                    var foundPositions = availablePoints
                        .Where(x => x.Position.Equals(position) && x.IsLowGround)
                        .Select(x => x.Position);
                    foreach (var pos in foundPositions)
                    {
                        foundUnfulfilledExpectedPositions.Add(pos);
                    }

                    continue;
                }

                var foundPos = availablePoints
                    .Where(x => x.Position.Equals(position) && x.IsHighGround)
                    .Select(x => x.Position);
                foreach (var pos in foundPos)
                {
                    foundUnfulfilledExpectedPositions.Add(pos);
                }
            }
            else if (checkElevation is CheckElevation.LowGround)
            {
                availablePoints
                    .Where(x => x.IsLowGround && x.Position == position)
                    .Should()
                    .NotBeEmpty($"Remaining low ground at {position} has to be unoccupied at {checkElevation} " +
                                $"for scenario {scenario}");
            }
        }

        foundUnfulfilledExpectedPositions.Should().BeSubsetOf(Array.Empty<Vector2Int>(), 
            $"Found positions should be occupied or inaccessible at {checkElevation} for scenario {scenario}");
    }

    private static void ExpectedHighGroundPositionsShouldBeAccessibleIn(IEnumerable<Point> availablePoints, 
        Vector2Int[] expectedFreeHighGroundPositions, string scenario)
    {
        expectedFreeHighGroundPositions.Should().BeSubsetOf(
            availablePoints.Where(x => x.IsHighGround).Select(x => x.Position), 
            $"Found high ground positions should be accessible for scenario {scenario}");
    }
    
    private void ExpectedPositionsShouldBeConnected(PathfindingSize pathfindingSize, 
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedNonConnectedPositionPairs, 
        ((Vector2Int, bool), (Vector2Int, bool))[] expectedConnectedPositionPairs, 
        string scenario)
    {
        var foundIncorrectlyConnectedPositionPairs = 
            GetConnectedPairs(pathfindingSize, expectedNonConnectedPositionPairs, true);
        var foundIncorrectlyNonConnectedPositionPairs = 
            GetConnectedPairs(pathfindingSize, expectedConnectedPositionPairs, false);

        foundIncorrectlyConnectedPositionPairs.Should().BeSubsetOf([],
            $"Found position pairs should be non-connected for scenario {scenario}");
        foundIncorrectlyNonConnectedPositionPairs.Should().BeSubsetOf([],
            $"Found position pairs should be connected for scenario {scenario}");
    }

    private Guid SetupAddingEntityInstance(Vector2Int entityPrimaryPosition, Vector2Int entitySize, 
        Team? team = null, bool? isOnHighGround = null, 
        IEnumerable<Vector2Int>? walkablePositions = null, 
        IList<IEnumerable<Vector2Int>>? ascendablePositions = null,
        IEnumerable<Vector2Int>? highGroundPositions = null, bool? isOpened = null)
    {
        var entityId = Guid.NewGuid();
        var entity = new PathfindingEntity(entityId, entityPrimaryPosition, entitySize, team ?? Team.Default,
            isOnHighGround ?? false,
            (p, t) => CanBeMovedThroughAt(p, t, entityId),
            (fp, tp, t) => AllowsConnectionBetweenPoints(fp, tp, t, entityId, 
                isOpened ?? false),
            (p, t) => CanBeMovedOnAt(p, t, entityId));

        _entities[entityId] = entity;
        _walkablePositionsByEntityId[entityId] = walkablePositions ?? new List<Vector2Int>();
        _ascendablesByEntityId[entityId] = ascendablePositions
                                           ?? new List<IEnumerable<Vector2Int>> { new List<Vector2Int>() };
        _highGroundsByEntityId[entityId] = highGroundPositions ?? new List<Vector2Int>();

        _pathfinding.AddOrUpdateEntity(entity);
        if (ascendablePositions != null)
            _pathfinding.AddAscendableHighGround(entityId, ascendablePositions);
        if (highGroundPositions != null)
            _pathfinding.AddHighGround(entityId, highGroundPositions);
        _pathfinding.UpdateAround(entityId);

        return entityId;
    }

    private bool AllowsConnectionBetweenPoints(Point fromPoint, Point toPoint, Team forTeam, 
        Guid entityId, bool isOpened)
    {
        var isSameTeam = _entities[entityId].Team.IsAllyTo(forTeam) || isOpened;

        var ascendablePositions = _ascendablesByEntityId[entityId]
            .SelectMany(inner => inner)
            .ToHashSet();
        
        return ascendablePositions.Contains(toPoint.Position) 
               && ((isSameTeam && fromPoint.IsLowGround) || fromPoint.IsHighGround);
    }

    private bool CanBeMovedThroughAt(Point point, Team forTeam, Guid entityId)
    {
        var entity = _entities[entityId];
        if (entity.IsOnHighGround && entity.Team.IsAllyTo(forTeam)) // means it's a unit
            return true;
        
        if (_walkablePositionsByEntityId[entityId].Any(point.Position.Equals))
            return true;

        if (HasHighGroundAt(point, entityId))
            return true;

        if (point.Position.IsInBoundsOf(
                _entities[entityId].Position,
                _entities[entityId].UpperBounds))
            return false;

        return true;
    }

    private bool CanBeMovedOnAt(Point point, Team forTeam, Guid entityId)
    {
        if (_walkablePositionsByEntityId[entityId].Any(point.Position.Equals))
            return true;

        if (HasHighGroundAt(point, entityId))
            return true;

        return point.Position.IsInBoundsOf(_entities[entityId].Position, _entities[entityId].UpperBounds) is false;
    }

    private bool HasHighGroundAt(Point point, Guid entityId)
    {
        if (point.IsLowGround)
            return false;

        var position = point.Position;

        if (position.IsInBoundsOf(
                _entities[entityId].Position,
                _entities[entityId].UpperBounds)
            is false)
            return false;

        if (CanBeMovedOnAtAscendable(position, entityId)
            || CanBeMovedOnAtHighGround(position, entityId))
            return true;

        return false;
    }

    private bool CanBeMovedOnAtAscendable(Vector2Int position, Guid entityId)
    {
        var ascendablePositions = _ascendablesByEntityId[entityId]
            .SelectMany(inner => inner)
            .ToHashSet();

        return ascendablePositions.Contains(position);
    }

    private bool CanBeMovedOnAtHighGround(Vector2Int position, Guid entityId)
        => _highGroundsByEntityId[entityId].Contains(position);
    
    private List<((Vector2Int, bool), (Vector2Int, bool))> GetConnectedPairs(
        PathfindingSize pathfindingSize, 
        IEnumerable<((Vector2Int, bool), (Vector2Int, bool))> positionPairs, 
        bool shouldBeConnected)
    {
        var result = new List<((Vector2Int, bool), (Vector2Int, bool))>();
        
        foreach (var (pointAEntry, pointBEntry) in positionPairs)
        {
            var (pointAPosition, pointAOnHighGround) = pointAEntry;
            var (pointBPosition, pointBOnHighGround) = pointBEntry;
            var pointA = _pathfinding.GetPointAt(pointAPosition, pointAOnHighGround, pathfindingSize);
            var pointB = _pathfinding.GetPointAt(pointBPosition, pointBOnHighGround, pathfindingSize);
            
            if (_pathfinding.IsConnectionTraversable(pointA, pointB, 
                    LowHighGroundConnector.Default, Team.Default, pathfindingSize) == shouldBeConnected)
                result.Add((pointAEntry, pointBEntry));
        }

        return result;
    }
    
    private Dictionary<int, Guid> UpdateEntitiesInScene(ChangeStep changeStep, 
        Dictionary<int, Guid> entitiesInScene, GivenEntity[] entities)
    {
        foreach (var addedEntityId in changeStep.AddedEntities)
        {
            if (entitiesInScene.ContainsKey(addedEntityId))
                continue;
                
            var entity = entities.Single(x => x.Id == addedEntityId);
            var guid = SetupAddingEntityInstance(entity.PrimaryPosition, entity.Size, Team.Default, false, 
                entity.Walkables.SelectMany(x => x.ToVectors()).ToHashSet(),
                entity.Ascendables.Select(x => x.AsEnumerable()).ToList(),
                entity.HighGrounds.SelectMany(x => x.ToVectors()).ToHashSet());
                
            entitiesInScene[addedEntityId] = guid;
        }
            
        foreach (var removedEntityId in changeStep.RemovedEntities)
        {
            _pathfinding.RemoveEntity(entitiesInScene[removedEntityId]);
            entitiesInScene.Remove(removedEntityId);
        }

        return entitiesInScene;
    }

    #endregion Helpers
}