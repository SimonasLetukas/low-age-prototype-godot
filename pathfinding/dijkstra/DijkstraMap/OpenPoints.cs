namespace DijkstraMap
{
    /// <summary>
    /// The points a search still has to settle, the cheapest first; of equally cheap ones the one that was added first,
    /// also when its cost was lowered since (an indexed binary heap).
    /// </summary>
    /// <param name="capacity">All point ids are below it.</param>
    internal sealed class OpenPoints(int capacity)
    {
        private readonly List<Entry> _heap = [];

        /// <summary>
        /// Where in the heap each point's own place is (<see cref="EnqueueOrUpdate"/>), counted from 1 (0: none).
        /// </summary>
        private readonly int[] _places = new int[capacity];
        private int _added;

        private readonly record struct Entry(int Point, float Cost, int Added, bool IsOwnPlace);

        /// <summary>Adds the point, also when it is in the queue already.</summary>
        public void Enqueue(int point, float cost) => Add(new Entry(point, cost, _added++, false));

        /// <summary>The point has one place in the queue: it is added there, or its cost there is changed.</summary>
        public void EnqueueOrUpdate(int point, float cost)
        {
            if (_places[point] is not (var place and > 0))
            {
                Add(new Entry(point, cost, _added++, true));
                return;
            }

            _heap[place - 1] = _heap[place - 1] with { Cost = cost };
            Down(place - 1);
            Up(_places[point] - 1);
        }

        public bool TryDequeue(out int point)
        {
            point = -1;
            if (_heap.Count == 0)
                return false;

            var first = _heap[0];
            point = first.Point;
            if (first.IsOwnPlace)
                _places[point] = 0;
            var last = _heap[^1];
            _heap.RemoveAt(_heap.Count - 1);
            if (_heap.Count > 0)
            {
                Put(last, 0);
                Down(0);
            }

            return true;
        }

        private void Add(Entry entry)
        {
            _heap.Add(entry);
            Up(_heap.Count - 1);
        }

        private void Up(int at)
        {
            var moving = _heap[at];
            while (at > 0 && IsBefore(moving, _heap[(at - 1) / 2]))
            {
                Put(_heap[(at - 1) / 2], at);
                at = (at - 1) / 2;
            }

            Put(moving, at);
        }

        private void Down(int at)
        {
            var moving = _heap[at];
            while (at * 2 + 1 is var child && child < _heap.Count)
            {
                if (child + 1 < _heap.Count && IsBefore(_heap[child + 1], _heap[child]))
                    child++;
                if (IsBefore(_heap[child], moving) is false)
                    break;

                Put(_heap[child], at);
                at = child;
            }

            Put(moving, at);
        }

        private void Put(Entry entry, int at)
        {
            _heap[at] = entry;
            if (entry.IsOwnPlace)
                _places[entry.Point] = at + 1;
        }

        private static bool IsBefore(Entry one, Entry other)
            => one.Cost < other.Cost || (one.Cost.Equals(other.Cost) && one.Added < other.Added);
    }
}
