using YWML.Src.Loader.Archive;
using YWML.Src.Net;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.Plugin
{
    public class CPluginService
    {
        private readonly string? _cacheDir;
        private readonly string _downloadUrl;
        private readonly HttpMessageHandler? _downloadHandler;

        public CPluginService(string? cacheDir = null, string? downloadUrl = null, HttpMessageHandler? downloadHandler = null)
        {
            _cacheDir = cacheDir;
            _downloadUrl = downloadUrl ?? CGeneralUtils.PLUGIN_DOWNLOAD_URL;
            _downloadHandler = downloadHandler;
        }

        private string GetCacheDir()
        {
            return _cacheDir ?? CGeneralUtils.PluginCacheDir;
        }

        public string GetCachedPluginPath(string titleId)
        {
            return Path.Combine(GetCacheDir(), titleId.ToUpperInvariant(), "plugin.3gx");
        }

        public bool IsCached(string titleId)
        {
            return !string.IsNullOrWhiteSpace(titleId) && File.Exists(GetCachedPluginPath(titleId));
        }

        public async Task<string> EnsurePluginAsync(string titleId, IProgress<string>? status = null, IProgress<int>? percent = null, bool forceRefresh = false, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(titleId))
            {
                throw new ArgumentException("A title ID is required.", nameof(titleId));
            }

            var normalizedTitleId = titleId.Trim().ToUpperInvariant();

            if (!forceRefresh && IsCached(normalizedTitleId))
            {
                return GetCachedPluginPath(normalizedTitleId);
            }

            var cacheDir = GetCacheDir();
            Directory.CreateDirectory(cacheDir);

            var archivePath = Path.Combine(cacheDir, $"plugin_download_{Guid.NewGuid():N}.tmp");

            try
            {
                status?.Report("Downloading plugin...");
                await CFileDownloader.DownloadAsync(_downloadUrl, archivePath, percent, _downloadHandler);
                cancellationToken.ThrowIfCancellationRequested();

                status?.Report("Extracting plugin...");
                ExtractArchivedPlugins(archivePath, cacheDir, normalizedTitleId, cancellationToken);
            }
            finally
            {
                if (File.Exists(archivePath))
                {
                    File.Delete(archivePath);
                }
            }

            return GetCachedPluginPath(normalizedTitleId);
        }

        private void ExtractArchivedPlugins(string archivePath, string cacheDir, string normalizedTitleId, CancellationToken cancellationToken)
        {
            byte[]? fallbackPlugin = null;

            using (var reader = CArchiveReaderFactory.Open(archivePath))
            {
                reader.ReadEntriesSequentially(
                    entry => !entry.IsDirectory && entry.FullName.EndsWith(".3gx", StringComparison.OrdinalIgnoreCase),
                    (entry, stream) =>
                    {
                        if (stream == null)
                        {
                            return;
                        }

                        cancellationToken.ThrowIfCancellationRequested();

                        using var buffer = new MemoryStream();
                        stream.CopyTo(buffer);
                        var pluginBytes = buffer.ToArray();

                        if (TryGetParentTitleId(entry.FullName, out var entryTitleId))
                        {
                            var entryPluginPath = Path.Combine(cacheDir, entryTitleId.ToUpperInvariant(), "plugin.3gx");
                            Directory.CreateDirectory(Path.GetDirectoryName(entryPluginPath)!);
                            File.WriteAllBytes(entryPluginPath, pluginBytes);
                        }

                        fallbackPlugin ??= pluginBytes;
                    });
            }

            var pluginPath = GetCachedPluginPath(normalizedTitleId);
            if (File.Exists(pluginPath))
            {
                return;
            }

            if (fallbackPlugin == null)
            {
                throw new InvalidDataException("Plugin archive does not contain a .3gx plugin file.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(pluginPath)!);
            File.WriteAllBytes(pluginPath, fallbackPlugin);
        }

        private static bool TryGetParentTitleId(string fullName, out string titleId)
        {
            titleId = string.Empty;

            var segments = fullName.Replace('\\', '/').Split('/');
            if (segments.Length < 2)
            {
                return false;
            }

            var parent = segments[^2];
            if (parent.Length != 16 || !parent.All(char.IsAsciiHexDigit))
            {
                return false;
            }

            titleId = parent;
            return true;
        }
    }
}
