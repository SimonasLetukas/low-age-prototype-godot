using System.Buffers.Binary;
using System.IO.Compression;

namespace LowAgeBalance;

/// <summary>
/// Reads the game's maps (assets/maps) without the engine, into the runner's text grid
/// (<see cref="MapDefinition.FromTextGrid"/>). Only the kind of PNG they are: colours by index, not interlaced.
/// </summary>
public static class MapImage
{
    /// <summary>What each colour is, as the game reads it (app/server/game/creator/Creator.cs).</summary>
    private static readonly Dictionary<int, char> Tiles = new()
        { [0xFFFFFF] = '.', [0x000000] = '^', [0xFF00FF] = '~', [0xFF0000] = 's', [0x00FF00] = 'c', [0x0000FF] = '*' };

    public static string ToTextGrid(byte[] png)
    {
        var (width, height, bits) = (0, 0, 0);
        var colours = new List<int>();
        var packed = new MemoryStream();
        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var data = png.AsSpan(at + 8, length);
            switch (System.Text.Encoding.ASCII.GetString(png, at + 4, 4))
            {
                case "IHDR":
                    (width, height, bits) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]), data[8]);
                    if (data[9] != 3 || data[12] != 0)
                        throw new NotSupportedException("Only a PNG with a palette, not interlaced, can be read as a map.");
                    break;
                case "PLTE":
                    for (var i = 0; i < length; i += 3)
                        colours.Add(data[i] << 16 | data[i + 1] << 8 | data[i + 2]);
                    break;
                case "IDAT":
                    packed.Write(data);
                    break;
            }

            at += length + 12;
        }

        packed.Position = 0;
        using var unpacked = new ZLibStream(packed, CompressionMode.Decompress);
        var rows = new List<string>();
        var (above, line) = (new byte[(width * bits + 7) / 8], new byte[(width * bits + 7) / 8]);
        for (var y = 0; y < height; y++)
        {
            var filter = unpacked.ReadByte();
            unpacked.ReadExactly(line);
            for (var i = 0; i < line.Length; i++)
                line[i] += Predicted(filter, i > 0 ? line[i - 1] : 0, above[i], i > 0 ? above[i - 1] : 0);

            var pixels = line;
            rows.Add(string.Concat(Enumerable.Range(0, width).Select(x =>
                Tiles.GetValueOrDefault(colours[pixels[x * bits / 8] >> (8 - bits - x * bits % 8) & (1 << bits) - 1], '.'))));
            (above, line) = (line, above);
        }

        return string.Join("\n", rows);
    }

    /// <summary>What a byte was stored as the difference to, by the PNG's filters.</summary>
    private static byte Predicted(int filter, int left, int up, int upLeft) => (byte)(filter switch
    {
        0 => 0,
        1 => left,
        2 => up,
        3 => (left + up) / 2,
        _ => new[] { left, up, upLeft }.MinBy(each => Math.Abs(left + up - upLeft - each))
    });
}
