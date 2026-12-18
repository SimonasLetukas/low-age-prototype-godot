namespace LowAgeVisualData;

/// <summary>
/// How something is drawn. Every kind of look is a type of its own (registered in <see cref="LookTypesBinder"/>), drawn
/// by its own engine code.
/// </summary>
/// <param name="Image">
/// The image standing for the look wherever a plain image is needed (buttons, boxes), e.g.
/// "res://assets/sprites/units/revs/slave indexed 1x1.png".
/// </param>
public abstract record Look(string Image);
