using System.Reflection;
using Tomlet;
using Tomlet.Models;
using YWML.Src.ConfigManager.DataClasses;
using YWML.Src.RemoteInstall.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.ConfigManager
{
    public static class CConfigManager
    {
        public static SConfigStructure Cfg = new();

        private static readonly Lazy<SConfigStructure> _defaultConfig = new(LoadDefaultConfig);
        private static readonly Lazy<IReadOnlyList<CSettingsField>> _settingsFields = new(LoadSettingsFields);

        private static string ReadInitialConfigFile()
        {
            string resourceName = "YWML.Core.config.toml";

            var assembly = Assembly.GetExecutingAssembly();
            using Stream stream = assembly.GetManifestResourceStream(resourceName);
            using StreamReader reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        public static void Initialize()
        {
            Cfg = LoadOrReset();

            if (Cfg.ExtensionLibraryURLs == null || Cfg.ExtensionLibraryURLs.Count == 0)
            {
                throw new InvalidDataException("Cannot find any extension library source URLs in config.toml. Please reinstall the application or add your own source URL for custom extensions.");
            }

            Cfg.FtpHost ??= string.Empty;
            Cfg.LastUsedTargetGame ??= string.Empty;
            Cfg.SkippedUpdateVersions ??= new List<string>();
            Cfg.FtpPort = NormalizeFtpPort(Cfg.FtpPort);
        }

        //Loads the saved config, falling back to the defaults if it's missing or unreadable (e.g. written by an
        //older, incompatible version) so a stale config can never crash startup.
        private static SConfigStructure LoadOrReset()
        {
            if (File.Exists(CGeneralUtils.WritableConfigPath))
            {
                try
                {
                    return ParseConfig(File.ReadAllText(CGeneralUtils.WritableConfigPath));
                }
                catch
                {
                    var fallback = ParseConfig(ReadInitialConfigFile());
                    fallback.IsUpdateFirstBoot = false;
                    SaveConfig(fallback);
                    return fallback;
                }
            }

            return ParseConfig(ReadInitialConfigFile());
        }

        private static SConfigStructure ParseConfig(string tomlText)
        {
            TomlDocument document = new TomlParser().Parse(tomlText);
            var config = TomletMain.To<SConfigStructure>(document);

            if (!document.ContainsKey(nameof(SConfigStructure.ExtensionLibraryURLs))
                && document.ContainsKey("ExtensionLibraryURL")
                && document.GetValue("ExtensionLibraryURL") is TomlString legacyUrl
                && !string.IsNullOrWhiteSpace(legacyUrl.Value))
            {
                config.ExtensionLibraryURLs = new List<string> { legacyUrl.Value.Trim() };
            }

            config.ExtensionLibraryURLs = NormalizeExtensionLibraryURLs(config.ExtensionLibraryURLs);

            if (!document.ContainsKey(nameof(SConfigStructure.EnableXpckMerging)))
            {
                config.EnableXpckMerging = true;
            }

            return config;
        }

        private static List<string> NormalizeExtensionLibraryURLs(IEnumerable<string>? urls)
        {
            var normalized = new List<string>();

            if (urls == null)
            {
                return normalized;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var url in urls)
            {
                var trimmed = url?.Trim();
                if (string.IsNullOrEmpty(trimmed) || !seen.Add(trimmed))
                {
                    continue;
                }

                normalized.Add(trimmed);
            }

            return normalized;
        }

        private static SConfigStructure LoadDefaultConfig()
        {
            var config = ParseConfig(ReadInitialConfigFile());
            config.ExtensionLibraryURLs = NormalizeExtensionLibraryURLs(config.ExtensionLibraryURLs);
            config.FtpHost ??= string.Empty;
            config.LastUsedTargetGame ??= string.Empty;
            config.SkippedUpdateVersions ??= new List<string>();
            config.FtpPort = NormalizeFtpPort(config.FtpPort);
            return config;
        }

        private static IReadOnlyList<CSettingsField> LoadSettingsFields()
        {
            return typeof(SConfigStructure)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .OrderBy(property => property.MetadataToken)
                .Select(property => (Property: property, Attribute: property.GetCustomAttribute<SettingsWindowAttribute>()))
                .Where(field => field.Attribute is not null)
                .Select(field => new CSettingsField(field.Property, field.Attribute!))
                .ToList();
        }

        private static void SaveConfig(SConfigStructure config)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CGeneralUtils.WritableConfigPath)!);
            File.WriteAllText(CGeneralUtils.WritableConfigPath, TomletMain.TomlStringFrom(config));
        }

        public static SConfigStructure GetDefaultConfig()
        {
            var config = _defaultConfig.Value;
            config.ExtensionLibraryURLs = new List<string>(config.ExtensionLibraryURLs ?? new List<string>());
            config.SkippedUpdateVersions = new List<string>(config.SkippedUpdateVersions ?? new List<string>());
            return config;
        }

        public static IReadOnlyList<CSettingsField> GetSettingsFields()
        {
            return _settingsFields.Value;
        }

        public static int NormalizeFtpPort(int port)
        {
            return port is > 0 and <= 65535 ? port : SFtpConnectionInfo.DEFAULT_PORT;
        }

        public static void UpdateConfig()
        {
            SaveConfig(Cfg);
        }

    }
}
