// A patch in transition (EntityPatch): what lies in the kept rectangle of tiles shows as it is; the rest shows within
// the radius around the centre (in tiles, the larger of the two distances), at the given opacity.
shader_type canvas_item;

// The world position of the centre of tile (0, 0), and half a tile's size in world units.
uniform vec2 origin;
uniform vec2 half_tile = vec2(8.0, 4.0);

// In tile coordinates, a tile (x, y) spanning from (x, y) to (x + 1, y + 1).
uniform vec2 keep_from = vec2(1.0, 1.0);
uniform vec2 keep_to = vec2(0.0, 0.0);
uniform vec2 centre;
uniform float radius = 1000000.0;
uniform float opacity = 1.0;

varying vec2 world;

void vertex()
{
	world = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment()
{
	vec2 d = (world - origin) / half_tile;
	vec2 tile = vec2(d.x + d.y + 1.0, d.y - d.x + 1.0) * 0.5;
	bool kept = all(greaterThanEqual(tile, keep_from)) && all(lessThanEqual(tile, keep_to));
	if (!kept)
	{
		vec2 distance = abs(tile - centre);
		if (max(distance.x, distance.y) > radius)
			discard;
		COLOR.a *= opacity;
	}
}
