namespace LowAgeVisualData;

/// <summary>
/// One layer of a preview: where it is drawn, around the preview's centre. Every kind is a type of its own (registered in
/// <see cref="LookTypesBinder"/>), whose area the core computes from the rules it names.
/// </summary>
public abstract record PreviewArea;
