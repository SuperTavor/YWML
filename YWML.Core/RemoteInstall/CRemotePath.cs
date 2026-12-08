namespace YWML.Src.RemoteInstall
{
    public static class CRemotePath
    {
        public const string MODDED_3DS_TITLE_PREFIX = "/luma/titles";
        public const string MODDED_3DS_PLUGINS_PREFIX = "/luma/plugins";
        public const string MODDED_3DS_MODS_PREFIX = "/mods";

        public static string GetModded3dsRomfsRoot(string titleId)
        {
            return Combine(MODDED_3DS_TITLE_PREFIX, $"{titleId}/romfs");
        }

        public static string GetModded3dsTitleRoot(string titleId)
        {
            return Combine(MODDED_3DS_TITLE_PREFIX, titleId);
        }

        public static string GetModded3dsPluginPath(string titleId)
        {
            return Combine(MODDED_3DS_PLUGINS_PREFIX, $"{titleId}/plugin.3gx");
        }

        public static string GetModded3dsPluginRomfsRoot(string titleId)
        {
            return Combine(MODDED_3DS_MODS_PREFIX, $"{titleId}/romfs");
        }

        public static string GetModded3dsPluginIpsRoot(string titleId)
        {
            return Combine(MODDED_3DS_MODS_PREFIX, $"{titleId}/ips");
        }

        public static string ToPosix(string path)
        {
            return (path ?? string.Empty).Replace("\\", "/");
        }

        public static string Combine(string root, string relativePath)
        {
            var normalizedRoot = ToPosix(root).TrimEnd('/');
            var normalizedRelative = ToPosix(relativePath).TrimStart('/');

            if (normalizedRoot.Length == 0)
            {
                return "/" + normalizedRelative;
            }

            if (normalizedRelative.Length == 0)
            {
                return normalizedRoot;
            }

            return normalizedRoot + "/" + normalizedRelative;
        }

        public static string? GetDirectoryName(string remotePath)
        {
            var normalized = ToPosix(remotePath);
            var lastSlash = normalized.LastIndexOf('/');

            if (lastSlash < 0)
            {
                return null;
            }

            if (lastSlash == 0)
            {
                return "/";
            }

            return normalized.Substring(0, lastSlash);
        }
    }
}
