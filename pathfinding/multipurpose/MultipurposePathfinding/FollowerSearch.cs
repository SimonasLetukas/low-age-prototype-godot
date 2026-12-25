namespace MultipurposePathfinding;

/// <summary>
/// The search of a source dragging its <see cref="Follower"/>: where the follower ends depends on the whole path, so it
/// searches pairs of points (the source's, the follower's) instead of the source's point alone. Each step of the
/// source, along its connections and at its costs, moves the follower by the follow; the cheapest way to each pair
/// within the range is found (the source's steps given by its caller: its graph's, or its own for a
/// <see cref="Passage"/> or a <see cref="Body"/>, see <see cref="MoverSteps"/>), and a point is available to the source
/// when one of its pairs leaves the follower where it can end and lets the source end there
/// (<see cref="Follower.MayEndAt(Point, IEnumerable{ValueTuple{Point, PathfindingSize}})"/>); the source steps onto the
/// follower only where it lets it pass (<see cref="Follower.LetsPass"/>). Searching a body, the searched points are its
/// footprint's corners: the follower follows the member it names as its source, every member must let it end and pass.
/// A point has at most (2 × leash + source size + follower size - 1)² positions of the follower per level once the source
/// has stepped (the follower is then within its leash).
/// </summary>
internal sealed class FollowerSearch
{
    private readonly record struct Pair(int Source, int Follower);

    private readonly Dictionary<Pair, (float Cost, Pair? Previous)> _reached = new();
    private readonly Dictionary<int, Pair> _bestPairBySourcePoint = new();
    private readonly List<Point> _available = [];
    private readonly Graph _graph;
    private readonly Shape _shape;
    private readonly Func<Point, Shape.Part, Point?> _partPoint;

    public Point From { get; }
    public float Range { get; }
    public LowHighGroundConnector Connector { get; }
    public Team Team { get; }
    public PathfindingSize Size { get; }
    public Follower Follower { get; }
    public Passage Passage { get; }
    public Body? Body { get; }

    /// <summary>
    /// The points available to the source in the order found (cheapest first): those with a pair leaving the follower
    /// where it can stand and may end.
    /// </summary>
    public IReadOnlyList<Point> Available => _available;

    private FollowerSearch(Graph graph, Point from, float range, LowHighGroundConnector connector, Team team,
        PathfindingSize size, Follower follower, Passage passage, Body? body, Shape shape,
        Func<Point, Shape.Part, Point?> partPoint)
    {
        _graph = graph;
        _shape = shape;
        _partPoint = partPoint;
        From = from;
        Range = range;
        Connector = connector;
        Team = team;
        Size = size;
        Follower = follower;
        Passage = passage;
        Body = body;
    }

    /// <param name="from">The searched point: the source's, or its body's footprint's corner.</param>
    /// <param name="size">The searched size: the source's, or its body's.</param>
    /// <param name="shape">The members standing in the searched footprint (the source alone without a body).</param>
    /// <param name="partPoint">Where a member stands, of its own graph, when the footprint's corner is on the point
    /// (null where it has no point).</param>
    /// <param name="getSteps">The searched steps from a point and what each costs.</param>
    public static FollowerSearch Run(Graph graph, Point from, float range, LowHighGroundConnector connector,
        Team team, PathfindingSize size, Follower follower, Passage passage, Body? body, Shape shape,
        Func<Point, Shape.Part, Point?> partPoint, Func<Point, bool> followerCanStandOn,
        Func<Point, IEnumerable<(Point To, float Cost)>> getSteps)
    {
        var search = new FollowerSearch(graph, from, range, connector, team, size, follower, passage, body, shape,
            partPoint);
        search.Run(followerCanStandOn, getSteps);
        return search;
    }

    public bool IsFor(Point from, float range, LowHighGroundConnector connector, Team team, PathfindingSize size,
        Follower follower, Passage passage, Body? body)
        => From.Equals(from) && Range.Equals(range) && IsFor(connector, team, size, follower, passage, body);

    public bool IsFor(LowHighGroundConnector connector, Team team, PathfindingSize size, Follower follower,
        Passage passage, Body? body)
        => Connector.Equals(connector) && Team.Equals(team) && Size.Equals(size) && Follower.Equals(follower)
           && Passage.Equals(passage) && Equals(Body, body);

    /// <summary>
    /// The searched path to the point which leaves the follower where it can stand and may end, the cheapest such path
    /// (not necessarily the cheapest path there), from the searched point; empty when there is none.
    /// </summary>
    public IList<Point> FindPath(Point to)
    {
        if (_bestPairBySourcePoint.TryGetValue(to.Id, out var pair) is false)
            return [];

        var path = new List<Point>();
        for (Pair? current = pair; current is not null; current = _reached[current.Value].Previous)
        {
            path.Add(_graph.GetPoint(current.Value.Source, Connector, Team, Size));
        }

        path.Reverse();
        return path;
    }

    /// <summary>
    /// Where the follower is while the source is at each point of the path (the first: where it stands), by the
    /// follow; null where a point is missing from its size's graph.
    /// </summary>
    public static IList<Point>? GetFollowerPoints(Graph graph, IList<Point> path, PathfindingSize sourceSize,
        Follower follower, LowHighGroundConnector connector)
    {
        if (graph.TryGetPoint(follower.Point.Id, connector, follower.Team, follower.Size, out var followerPoint)
            is false)
            return null;

        var points = new List<Point> { followerPoint };
        for (var step = 1; step < path.Count; step++)
        {
            if (TryFollow(graph, follower, followerPoint, path[step - 1], path[step], sourceSize, connector,
                    out followerPoint) is false)
                return null;

            points.Add(followerPoint);
        }

        return points;
    }

    /// <summary>Where the follower goes when its source steps (see <see cref="Follower.Follow"/>), as a point of its
    /// graph; false where the position has no point of it.</summary>
    internal static bool TryFollow(Graph graph, Follower follower, Point followerPoint, Point sourceFrom,
        Point sourceTo, PathfindingSize sourceSize, LowHighGroundConnector connector, out Point next)
    {
        var (position, isHighGround) = follower.Follow(followerPoint, sourceFrom, sourceTo, sourceSize,
            candidate => graph.ContainsPoint(candidate, connector, follower.Team, follower.Size, false));

        if (graph.TryGetPointId(position, connector, follower.Team, follower.Size, out var id, isHighGround)
            || graph.TryGetPointId(position, connector, follower.Team, follower.Size, out id, isHighGround is false))
        {
            next = graph.GetPoint(id, connector, follower.Team, follower.Size);
            return true;
        }

        next = null!;
        return false;
    }

    private void Run(Func<Point, bool> followerCanStandOn, Func<Point, IEnumerable<(Point To, float Cost)>> getSteps)
    {
        if (_graph.TryGetPoint(Follower.Point.Id, Connector, Follower.Team, Follower.Size, out var followerStart)
            is false)
            return;

        var source = _shape.SourceOf(Follower);
        var canStandOnByFollowerPoint = new Dictionary<int, bool>();
        var settled = new HashSet<Pair>();
        var queue = new PriorityQueue<Pair, float>();
        var start = new Pair(From.Id, followerStart.Id);
        _reached[start] = (0f, null);
        queue.Enqueue(start, 0f);

        while (queue.TryDequeue(out var pair, out var cost))
        {
            if (settled.Add(pair) is false)
                continue;

            var searchedPoint = _graph.GetPoint(pair.Source, Connector, Team, Size);
            var followerPoint = _graph.GetPoint(pair.Follower, Connector, Follower.Team, Follower.Size);
            if (_partPoint(searchedPoint, source) is not { } sourcePoint)
                continue;

            if (_bestPairBySourcePoint.ContainsKey(pair.Source) is false
                && Members(searchedPoint) is { } members
                && Follower.MayEndAt(followerPoint, members))
            {
                if (canStandOnByFollowerPoint.TryGetValue(pair.Follower, out var canStandOn) is false)
                {
                    canStandOn = followerCanStandOn(followerPoint);
                    canStandOnByFollowerPoint[pair.Follower] = canStandOn;
                }

                if (canStandOn)
                {
                    _bestPairBySourcePoint[pair.Source] = pair;
                    _available.Add(searchedPoint);
                }
            }

            foreach (var (to, stepCost) in getSteps(searchedPoint))
            {
                var nextCost = cost + stepCost;
                if (nextCost > Range
                    || _partPoint(to, source) is not { } sourceTo
                    || LetsPass(followerPoint, to) is false
                    || TryFollow(_graph, Follower, followerPoint, sourcePoint, sourceTo, source.Size, Connector,
                        out var nextFollowerPoint) is false)
                    continue;

                var next = new Pair(to.Id, nextFollowerPoint.Id);
                if (settled.Contains(next)
                    || (_reached.TryGetValue(next, out var reached) && reached.Cost <= nextCost))
                    continue;

                _reached[next] = (nextCost, pair);
                queue.Enqueue(next, nextCost);
            }
        }
    }

    /// <summary>Where each member stands with the footprint's corner on the point; null where one has no point.</summary>
    private List<(Point Point, PathfindingSize Size)>? Members(Point searchedPoint)
    {
        var members = new List<(Point, PathfindingSize)>();
        foreach (var part in _shape.Parts)
        {
            if (_partPoint(searchedPoint, part) is not { } point)
                return null;

            members.Add((point, part.Size));
        }

        return members;
    }

    private bool LetsPass(Point followerPoint, Point searchedTo) => _shape.Parts
        .All(part => _partPoint(searchedTo, part) is { } point
                     && Follower.LetsPass(followerPoint, point, part.Size, part.Team));
}
