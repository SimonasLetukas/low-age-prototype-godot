using System;
using System.Linq;
using Godot;
using LowAgeCommon;
using Area = LowAgeCommon.Area;

/// <summary>
/// What a patch shows while it changes from one area to another, in tile coordinates (tile (x, y) spans from (x, y) to
/// (x + 1, y + 1)): it appears without a previous area and disappears without a next one. A growing patch draws its
/// next area and brings in what is new; a shrinking one draws its previous area and takes away what goes. What both
/// areas share stays as it is.
/// </summary>
public sealed record PatchChange(Area? From, Area? To)
{
    public bool Grows => From is not { } from || (To is { } to && to.Size.X * to.Size.Y >= from.Size.X * from.Size.Y);

    /// <summary>The area drawn while it changes.</summary>
    public Area Drawn => Grows ? To!.Value : From!.Value;

    /// <summary>What both areas share (shown as it is), none when it appears or disappears.</summary>
    public (Vector2 From, Vector2 To)? Kept => From is { } from && To is { } to ? Intersection(from, to) : null;

    /// <summary>
    /// The centre it grows from or shrinks to: the next area's, or the previous one's when it disappears.
    /// </summary>
    public Vector2 Centre => CentreOf(To ?? From!.Value);

    /// <summary>How far from the centre (in tiles) what comes or goes reaches at the start and the end.</summary>
    public (float Start, float End) Radius => Grows
        ? (From is { } from ? Extent(from) : 0, Extent(To!.Value))
        : (Extent(From!.Value), To is { } to ? Extent(to) : 0);

    /// <summary>How large the drawn area is at the start and the end, compared with its own size.</summary>
    public (float Start, float End) Scale => Grows
        ? (From is { } from ? Extent(from) / Extent(To!.Value) : 0, 1)
        : (1, To is { } to ? Extent(to) / Extent(From!.Value) : 0);

    /// <summary>How opaque what comes or goes is at the start and the end.</summary>
    public (float Start, float End) Opacity => Grows ? (0, 1) : (1, 0);

    private static Vector2 CentreOf(Area area) 
        => new(area.Start.X + area.Size.X / 2f, area.Start.Y + area.Size.Y / 2f);

    /// <summary>The farthest corner of the area from the centre (the larger of the two distances).</summary>
    private float Extent(Area area)
    {
        var centre = Centre;
        return new[] { area.Start.X - centre.X, area.Start.X + area.Size.X - centre.X }
            .SelectMany(x => new[] { area.Start.Y - centre.Y, area.Start.Y + area.Size.Y - centre.Y },
                (x, y) => Math.Max(Math.Abs(x), Math.Abs(y)))
            .Max();
    }

    private static (Vector2 From, Vector2 To)? Intersection(Area one, Area other)
    {
        var from = new Vector2(Math.Max(one.Start.X, other.Start.X), Math.Max(one.Start.Y, other.Start.Y));
        var to = new Vector2(Math.Min(one.Start.X + one.Size.X, other.Start.X + other.Size.X),
            Math.Min(one.Start.Y + one.Size.Y, other.Start.Y + other.Size.Y));
        return from.X < to.X && from.Y < to.Y ? (from, to) : null;
    }
}
