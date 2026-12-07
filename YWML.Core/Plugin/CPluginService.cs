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

        public string GetCachedPluginPath()
        {
            return Path.Combine(GetCacheDir(), "plugin.3gx");
        }

        public bool IsCached()
        {
            return File.Exists(GetCachedPluginPath());
        }

        public async Task<string> EnsurePluginAsync(IProgress<string>? status = null, IProgress<int>? percent = null, bool forceRefresh = false, CancellationToken cancellationToken = default)
        {
            if (!forceRefresh && IsCached())
            {
                return GetCachedPluginPath();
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
                ExtractPlugin(archivePath, cancellationToken);
            }
            finally
            {
                if (File.Exists(archivePath))
                {
                    File.Delete(archivePath);
                }
            }

            return GetCachedPluginPath();
        }

        private void ExtractPlugin(string archivePath, CancellationToken cancellationToken)
        {
            var pluginPath = GetCachedPluginPath();
            Directory.CreateDirectory(Path.GetDirectoryName(pluginPath)!);

            var extracted = false;

            using (var reader = CArchiveReaderFactory.Open(archivePath))
            {
                reader.ReadEntriesSequentially(
                    entry => !extracted && !entry.IsDirectory && entry.FullName.EndsWith(".3gx", StringComparison.OrdinalIgnoreCase),
                    (entry, stream) =>
                    {
                        if (stream == null)
                        {
                            return;
                        }

                        cancellationToken.ThrowIfCancellationRequested();

                        using var target = new FileStream(pluginPath, FileMode.Create, FileAccess.Write, FileShare.None);
                        stream.CopyTo(target);
                        extracted = true;
                    });
            }

            if (!extracted)
            {
                throw new InvalidDataException("Plugin archive does not contain a .3gx plugin file.");
            }
        }
    }
}
