namespace LowAgeData
{
    /// <summary>
    /// Content which players can read about. What it looks like is not rules data: the visual data set
    /// (LowAgeVisualData) has it, keyed by the content's id.
    /// </summary>
    public interface IDisplayable
    {
        public string DisplayName { get; }
        public string Description { get; }
    }
}
