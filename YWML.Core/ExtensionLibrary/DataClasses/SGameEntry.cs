namespace YWML.Src.ExtensionLibrary.DataClasses
{
    public sealed class SInstalledExtensionEntry
    {
        public required string Id { get; init; }
        public required CInstalledExtensionMetadata Metadata { get; init; }
    }

    public sealed class SGameEntry
    {
        public required string DisplayName { get; init; }
        public required string TitleId { get; init; }
        public string? Region { get; init; }
        public required bool SupportsPlugin { get; init; }
        public bool IsDisableAutoInstall { get; init; }
        public required IReadOnlyList<SInstalledExtensionEntry> InstalledExtensions { get; init; }
        public required IReadOnlyList<CExtension> AvailableExtensions { get; init; }

        public bool HasInstalledExtension => InstalledExtensions.Count > 0;
        public bool HasAnyExtension => InstalledExtensions.Count > 0 || AvailableExtensions.Count > 0;
        public bool RequiresExtensionInstall => !SupportsPlugin && !HasInstalledExtension;
    }
}
