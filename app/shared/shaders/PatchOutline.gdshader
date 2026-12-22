// The outline of an entity drawn as a patch (EntityPatch), on the CanvasGroup the patch is drawn in: a pixel of the
// game around the patch's own shape, coloured like the entity shader's outline.
shader_type canvas_item;
render_mode unshaded;

#include "res://app/shared/shaders/Outline.gdshaderinc"

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
uniform vec4 outline_color : source_color;
uniform bool change_outline_color = true;
// How many screen pixels a pixel of the game spans (the camera's zoom).
uniform float pixel_scale = 1.0;

void fragment()
{
	vec4 colour = textureLod(screen_texture, SCREEN_UV, 0.0);
	// A canvas group draws its children premultiplied
	if (colour.a > 0.0001)
		colour.rgb /= colour.a;

	if (colour.a <= 0.01)
	{
		vec2 step = SCREEN_PIXEL_SIZE * pixel_scale;
		float around = 0.0;
		for (int x = -1; x <= 1; x += 1)
			for (int y = -1; y <= 1; y += 1)
				around = max(around, textureLod(screen_texture, SCREEN_UV + vec2(float(x), float(y)) * step, 0.0).a);
		if (around > 0.01)
			colour = outline_colour(outline_color, change_outline_color);
	}

	COLOR *= colour;
}
