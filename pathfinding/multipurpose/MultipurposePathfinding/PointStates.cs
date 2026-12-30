using LowAgeCommon.Copying;

namespace MultipurposePathfinding;

/// <summary>What can change about a point of a graph (its id says where it is).</summary>
internal struct PointState
{
    public bool Exists;
    public bool IsSetImpassable;
    public bool ConnectedToLowGround;
    public int OriginalTerrainIndex;
    public int HighGroundAscensionLevel;
}

/// <summary>
/// The states of a graph's points by id, cut into pages: a copy (<see cref="Copy"/>) shares them with the original until
/// either writes to one, which then gets its own.
/// </summary>
internal sealed class PointStates : ICopiesItself
{
    private const int PageBits = 6;
    private const int PageMask = (1 << PageBits) - 1;

    private readonly Page[] _pages;

    /// <summary>Who may write to a page: a page with another owner is shared and copied first.</summary>
    private object _owner;

    /// <param name="capacity">All point ids are below it.</param>
    public PointStates(int capacity)
    {
        _owner = new object();
        _pages = Enumerable.Range(0, (capacity >> PageBits) + 1)
            .Select(_ => new Page(_owner, new PointState[1 << PageBits])).ToArray();
    }

    private PointStates(Page[] pages)
    {
        _owner = new object();
        _pages = pages;
    }

    public PointStates Copy()
    {
        _owner = new object();
        return new PointStates((Page[])_pages.Clone());
    }

    object ICopiesItself.CopyItself(ObjectCopier copier) => Copy();

    /// <summary>The state to read; the default one outside the graph.</summary>
    public PointState this[int id]
        => (uint)(id >> PageBits) < (uint)_pages.Length ? _pages[id >> PageBits].States[id & PageMask] : default;

    /// <summary>The state to write to.</summary>
    public ref PointState Own(int id)
    {
        ref var page = ref _pages[id >> PageBits];
        if (ReferenceEquals(page.Owner, _owner) is false)
            page = new Page(_owner, (PointState[])page.States.Clone());

        return ref page.States[id & PageMask];
    }

    private readonly record struct Page(object Owner, PointState[] States);
}
