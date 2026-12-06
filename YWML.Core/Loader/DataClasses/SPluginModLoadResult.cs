namespace YWML.Src.Loader.DataClasses
{
    public sealed class SPluginModLoadResult
    {
        public required Dictionary<string, string> LooseFiles { get; init; }
        public required Dictionary<string, byte[]> MergedFiles { get; init; }
        public required Dictionary<string, string> IpsFiles { get; init; }
        public required Dictionary<string, string> ExeFsFiles { get; init; }
    }
}
