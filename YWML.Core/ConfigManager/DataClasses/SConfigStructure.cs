using YWML.Src.Install.DataClasses;

namespace YWML.Src.ConfigManager.DataClasses
{
    public struct SConfigStructure
    {
        [SettingsWindow(SSettingControl.StringList, "Extension library URLs", Description = "URLs used to fetch available game extensions.", AllowEmpty = false, IsUrl = true, Resettable = true)]
        public List<string> ExtensionLibraryURLs { get; set; }

        public bool IsUpdateFirstBoot { get; set; }

        [SettingsWindow(SSettingControl.TextBox, "Default server IP", Section = "FTP (3DS)")]
        public string FtpHost { get; set; }

        [SettingsWindow(SSettingControl.NumericUpDown, "Port", Section = "FTP (3DS)", Min = 1, Max = 65535)]
        public int FtpPort { get; set; }

        [SettingsWindow(SSettingControl.CheckBox, "Enable XPCK merging", Section ="Advanced")]
        public bool EnableXpckMerging { get; set; } = true;

        public SInstallMode LastUsedInstallMode { get; set; }
        public string LastUsedTargetGame { get; set; }

        public List<string> SkippedUpdateVersions { get; set; }

        public SConfigStructure()
        {

        }
    }
}
