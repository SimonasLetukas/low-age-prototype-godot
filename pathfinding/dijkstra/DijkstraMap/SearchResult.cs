namespace DijkstraMap
{
    /// <summary>
    /// What a search found: the points it settled, in the order of their costs, and for each point it reached what
    /// getting there costs and the point it is reached from.
    /// </summary>
    internal sealed class SearchResult
    {
        private float[] _costs = [];
        private int[] _directions = [];

        /// <summary>The search each point was last reached in: another one's values don't count.</summary>
        private int[] _reachedIn = [];
        private int _search;

        /// <summary>The points settled, sorted by their cost.</summary>
        public List<int> Settled { get; private set; } = [];

        /// <param name="capacity">All point ids are below it.</param>
        public void Start(int capacity)
        {
            if (_costs.Length < capacity)
            {
                _costs = new float[capacity];
                _directions = new int[capacity];
                _reachedIn = new int[capacity];
                _search = 0;
            }

            _search++;
            Settled.Clear();
        }

        public void Reach(int point, float cost, int from)
        {
            _costs[point] = cost;
            _directions[point] = from;
            _reachedIn[point] = _search;
        }

        public void Settle(int point) => Settled.Add(point);

        public bool IsReached(int point) => (uint)point < (uint)_reachedIn.Length && _search > 0
                                                                                  && _reachedIn[point] == _search;

        public float CostOf(int point) => IsReached(point) ? _costs[point] : float.PositiveInfinity;

        public int? DirectionOf(int point) => IsReached(point) ? _directions[point] : null;

        public IEnumerable<int> Reached() => Enumerable.Range(0, _reachedIn.Length).Where(IsReached);

        public SearchResult Copy() => _search == 0
            ? new SearchResult()
            : new SearchResult
            {
                _costs = (float[])_costs.Clone(), _directions = (int[])_directions.Clone(),
                _reachedIn = (int[])_reachedIn.Clone(), _search = _search, Settled = [..Settled]
            };
    }
}
