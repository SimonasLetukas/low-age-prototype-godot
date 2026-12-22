// The colour of an entity's outline: the given one, pulsing while it changes (a hovered or selected entity).
vec4 outline_colour(vec4 colour, bool changing)
{
	if (changing)
		colour = colour - ((sin(TIME * 6.0) + 1.0) / 5.0) - 0.08;
	colour.a = 1.0;
	return colour;
}
