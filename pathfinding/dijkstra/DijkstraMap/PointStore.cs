namespace DijkstraMap
{
    /// <summary>
    /// The points of a <see cref="Dijkstra"/> by id (0 and up): the terrain of each and its connections in both
    /// directions, in flat arrays cut into pages of <see cref="PageSize"/> ids. A copy (<see cref="Copy"/>) shares the
    /// pages with the original until either writes to one, which then gets its own: copying costs next to nothing, however
    /// large the graph. The connections of a point keep the order they were made in (a removed one's place goes to the
    /// next), which decides between equally short paths.
    /// </summary>
    internal sealed class PointStore
    {
        private const int PageBits = 6;
        private const int PageSize = 1 << PageBits;
        private const int PageMask = PageSize - 1;

        /// <summary>The connections one point has room for at first; a page makes more room when a point needs it.</summary>
        private const int InitialRoom = 8;

        private Page?[] _pages = [];

        /// <summary>Who may write to a page: a page with another owner is shared and copied first.</summary>
        private object _owner = new();

        private HashSet<int>? _grid;

        /// <summary>How many points there are.</summary>
        public int Count { get; private set; }

        /// <summary>All ids are below it.</summary>
        public int Capacity => _pages.Length << PageBits;

        public PointStore Copy()
        {
            _owner = new object();
            return new PointStore { _pages = (Page?[])_pages.Clone(), Count = Count, _grid = _grid };
        }

        /// <summary>
        /// Whether the points were added as a grid: a search then has one place for each in its queue (see
        /// <see cref="Dijkstra"/>, its search).
        /// </summary>
        public bool AreOfGrid(int one, int other) => _grid is { } grid && grid.Contains(one) && grid.Contains(other);

        public void MarkAsGrid(IEnumerable<int> ids) => _grid = [.._grid ?? [], ..ids]; // copies share the set

        public void ForgetGrid() => _grid = null;

        public bool Has(int id) => PageOf(id) is { } page && page.Exists[id & PageMask];

        /// <summary>Adds the point without connections, or resets it to that.</summary>
        public void AddOrReplace(int id, int terrain)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(id);

            var page = OwnPage(id);
            var at = id & PageMask;
            if (page.Exists[at] is false)
                Count++;

            page.Exists[at] = true;
            page.Terrain[at] = terrain;
            page.Outgoing.Reset(at);
            page.Incoming.Reset(at);
        }

        /// <summary>Removes the point and every connection from and to it.</summary>
        public void Remove(int id)
        {
            var page = OwnPage(id);
            var at = id & PageMask;
            foreach (var (target, _) in page.Outgoing.Of(at))
                if (target != id)
                    OwnPage(target).Incoming.Remove(target & PageMask, id);
            foreach (var (source, _) in page.Incoming.Of(at))
                if (source != id)
                    OwnPage(source).Outgoing.Remove(source & PageMask, id);

            page.Exists[at] = false;
            page.Outgoing.Reset(at);
            page.Incoming.Reset(at);
            Count--;
        }

        public int TerrainOf(int id, int fallback)
            => PageOf(id) is { } page && page.Exists[id & PageMask] ? page.Terrain[id & PageMask] : fallback;

        public void SetTerrain(int id, int terrain)
        {
            if (PageOf(id)!.Terrain[id & PageMask] != terrain)
                OwnPage(id).Terrain[id & PageMask] = terrain;
        }

        /// <summary>The connection's weight; null without one.</summary>
        public float? WeightOf(int source, int target)
            => target >= 0 && PageOf(source) is { } page
                           && page.Outgoing.Find(source & PageMask, target) is var index and >= 0
                ? page.Outgoing.Weights[index]
                : null;

        /// <summary>Connects the two (both exist) in that direction, or changes the connection's weight.</summary>
        public void Connect(int source, int target, float weight)
        {
            var page = PageOf(source)!;
            var index = page.Outgoing.Find(source & PageMask, target);
            if (index >= 0 && page.Outgoing.Weights[index].Equals(weight))
                return;

            OwnPage(source).Outgoing.Set(source & PageMask, target, weight);
            OwnPage(target).Incoming.Set(target & PageMask, source, weight);
        }

        public void Disconnect(int source, int target)
        {
            OwnPage(source).Outgoing.Remove(source & PageMask, target);
            OwnPage(target).Incoming.Remove(target & PageMask, source);
        }

        /// <summary>The connections from the point, or those to it, in the order they were made.</summary>
        public Connections ConnectionsOf(int id, bool incoming) => PageOf(id) is { } page
            ? (incoming ? page.Incoming : page.Outgoing).Of(id & PageMask)
            : default;

        private Page? PageOf(int id)
        {
            var index = id >> PageBits;
            return (uint)index < (uint)_pages.Length ? _pages[index] : null;
        }

        private Page OwnPage(int id)
        {
            var index = id >> PageBits;
            if (index >= _pages.Length)
                Array.Resize(ref _pages, index + 1);

            var page = _pages[index];
            if (page is not null && ReferenceEquals(page.Owner, _owner))
                return page;

            return _pages[index] = page is null ? new Page(_owner) : new Page(_owner, page);
        }

        private sealed class Page
        {
            public readonly object Owner;
            public readonly bool[] Exists;
            public readonly int[] Terrain;
            public readonly Links Outgoing;
            public readonly Links Incoming;

            public Page(object owner)
            {
                Owner = owner;
                Exists = new bool[PageSize];
                Terrain = new int[PageSize];
                Outgoing = new Links();
                Incoming = new Links();
            }

            public Page(object owner, Page from)
            {
                Owner = owner;
                Exists = (bool[])from.Exists.Clone();
                Terrain = (int[])from.Terrain.Clone();
                Outgoing = new Links(from.Outgoing);
                Incoming = new Links(from.Incoming);
            }
        }

        /// <summary>One direction of a page's connections: per point, up to a number of others with their weights.</summary>
        private sealed class Links
        {
            private const int NoPlace = -1;

            private int _room;
            private int[] _others;
            private readonly int[] _used;

            /// <summary>
            /// The place freed last, by point; a free place holds the one freed before it (as <c>-2 - place</c>).
            /// </summary>
            private readonly int[] _free;

            public float[] Weights { get; private set; }

            public Links()
            {
                _room = InitialRoom;
                _others = new int[PageSize * InitialRoom];
                Weights = new float[PageSize * InitialRoom];
                _used = new int[PageSize];
                _free = new int[PageSize];
                Array.Fill(_free, NoPlace);
            }

            public Links(Links from)
            {
                _room = from._room;
                _others = (int[])from._others.Clone();
                Weights = (float[])from.Weights.Clone();
                _used = (int[])from._used.Clone();
                _free = (int[])from._free.Clone();
            }

            public void Reset(int at)
            {
                _used[at] = 0;
                _free[at] = NoPlace;
            }

            public int Find(int at, int other)
            {
                var start = at * _room;
                var found = _others.AsSpan(start, _used[at]).IndexOf(other);
                return found < 0 ? NoPlace : start + found;
            }

            public void Set(int at, int other, float weight)
            {
                var index = Find(at, other);
                if (index < 0)
                {
                    if (_free[at] is var freed and >= 0)
                    {
                        index = at * _room + freed;
                        _free[at] = -2 - _others[index];
                    }
                    else
                    {
                        if (_used[at] == _room)
                            MakeRoom();
                        index = at * _room + _used[at]++;
                    }

                    _others[index] = other;
                }

                Weights[index] = weight;
            }

            public void Remove(int at, int other)
            {
                var index = Find(at, other);
                if (index < 0)
                    return;

                _others[index] = -2 - _free[at];
                _free[at] = index - at * _room;
            }

            public Connections Of(int at)
                => new(_others.AsSpan(at * _room, _used[at]), Weights.AsSpan(at * _room, _used[at]));

            private void MakeRoom()
            {
                var room = _room * 2;
                var others = new int[PageSize * room];
                var weights = new float[PageSize * room];
                for (var at = 0; at < PageSize; at++)
                {
                    Array.Copy(_others, at * _room, others, at * room, _used[at]);
                    Array.Copy(Weights, at * _room, weights, at * room, _used[at]);
                }

                _room = room;
                _others = others;
                Weights = weights;
            }
        }

        /// <summary>A point's connections in one direction, to be enumerated before the graph is changed.</summary>
        public readonly ref struct Connections(ReadOnlySpan<int> others, ReadOnlySpan<float> weights)
        {
            private readonly ReadOnlySpan<int> _others = others;
            private readonly ReadOnlySpan<float> _weights = weights;

            public Enumerator GetEnumerator() => new(_others, _weights);

            public ref struct Enumerator(ReadOnlySpan<int> others, ReadOnlySpan<float> weights)
            {
                private readonly ReadOnlySpan<int> _others = others;
                private readonly ReadOnlySpan<float> _weights = weights;
                private int _index = -1;

                public readonly (int Other, float Weight) Current => (_others[_index], _weights[_index]);

                public bool MoveNext()
                {
                    while (++_index < _others.Length)
                        if (_others[_index] >= 0)
                            return true;
                    return false;
                }
            }
        }
    }
}
