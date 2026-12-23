using System.Collections.Generic;
using Godot;

/// <summary>
/// The frames of an animated sprite shown one after another in a loop, each for the same time. Its phase (where in the
/// loop it starts) keeps sprites created together from flickering in step.
/// </summary>
public class FrameLoop
{
    private readonly IReadOnlyList<Texture2D> _frames;
    private readonly double _frameSeconds;
    private double _elapsed;
    private int _index;

    public FrameLoop(IReadOnlyList<Texture2D> frames, double frameSeconds, int phase)
    {
        _frames = frames;
        _frameSeconds = frameSeconds;
        var position = (uint)phase % 1000 / 1000.0 * frames.Count * frameSeconds;
        _index = (int)(position / frameSeconds) % frames.Count;
        _elapsed = position - _index * frameSeconds;
    }

    public bool IsAnimated => _frames.Count > 1 && _frameSeconds > 0;

    public Texture2D Current => _frames[_index];

    /// <summary>Lets the time pass; the frame to show when it changed, otherwise none.</summary>
    public Texture2D? Advance(double seconds)
    {
        if (IsAnimated is false)
            return null;

        _elapsed += seconds;
        if (_elapsed < _frameSeconds)
            return null;

        var passed = (int)(_elapsed / _frameSeconds);
        _elapsed -= passed * _frameSeconds;
        _index = (_index + passed) % _frames.Count;
        return Current;
    }
}
