namespace YWML.Src.Plugin.DataClasses
{
    public sealed class SPluginGame
    {
        public required string Name { get; init; }
        public required string Region { get; init; }
        public required string TitleId { get; init; }

        public string DisplayName => $"{Name} ({Region})";
    }
}
