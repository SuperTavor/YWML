namespace YWML.Src.ConfigManager.DataClasses
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class SettingsWindowAttribute : Attribute
    {
        public SettingsWindowAttribute(SSettingControl control, string displayName)
        {
            Control = control;
            DisplayName = displayName;
        }

        public SSettingControl Control { get; }
        public string DisplayName { get; }
        public string? Description { get; init; }
        public string? Section { get; init; }
        public int Min { get; init; }
        public int Max { get; init; }
        public bool AllowEmpty { get; init; } = true;
        public bool IsUrl { get; init; }
        public bool Resettable { get; init; }
    }
}
