using System.Runtime.ExceptionServices;
using Newtonsoft.Json;
using YWML.Src.ConfigManager;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.ExtensionLibrary
{
    public class CExtensionLibrary
    {
        public CExtensionLibInfo ExtensionInfo = new();
        //string is id
        public Dictionary<string, CInstalledExtensionMetadata> InstalledList = new();

        public void LoadInstalledList()
        {
            if (!File.Exists(CGeneralUtils.ExtensionInstalledList))
            {
                return;
            }

            var installedListJson = File.ReadAllText(CGeneralUtils.ExtensionInstalledList);
            if (installedListJson == string.Empty)
            {
                return;
            }

            InstalledList = DeserializeInstalledListOrReset(installedListJson);
            RemoveMissingExtensions();
        }

        public void SaveInstalledList()
        {
            Directory.CreateDirectory(CGeneralUtils.ExtensionInstallDirectory);
            File.WriteAllText(CGeneralUtils.ExtensionInstalledList, JsonConvert.SerializeObject(InstalledList));
        }

        private void RemoveMissingExtensions()
        {
            var missing = InstalledList.Keys
                .Where(id => !File.Exists(GetInstalledFaPath(id)))
                .ToList();

            if (missing.Count == 0)
            {
                return;
            }

            foreach (var id in missing)
            {
                InstalledList.Remove(id);
            }

            SaveInstalledList();
        }

        private static string GetInstalledFaPath(string id)
        {
            return Path.Combine(CGeneralUtils.ExtensionInstallDirectory, id, "patchable.fa");
        }

        private static Dictionary<string, CInstalledExtensionMetadata> DeserializeInstalledListOrReset(string json)
        {
            try
            {
                return JsonConvert.DeserializeObject<Dictionary<string, CInstalledExtensionMetadata>>(json) ?? new();
            }
            catch
            {
                return new();
            }
        }

        public void FetchData(HttpMessageHandler? handler = null)
        {
            var urls = CConfigManager.Cfg.ExtensionLibraryURLs?
                .Select(url => url?.Trim())
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Cast<string>()
                .ToList() ?? new List<string>();

            if (urls.Count == 0)
            {
                throw new InvalidOperationException("No extension library source URLs are configured.");
            }

            using var client = handler != null ? new HttpClient(handler, disposeHandler: false) : new HttpClient();

            var categories = new List<string>();
            var seenCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var extensions = new List<CExtension>();
            var extensionIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var succeededCount = 0;
            Exception? lastException = null;

            foreach (var url in urls)
            {
                try
                {
                    var json = client.GetStringAsync(url).GetAwaiter().GetResult();
                    var info = JsonConvert.DeserializeObject<CExtensionLibInfo>(json);

                    if (info == null)
                    {
                        lastException = new JsonException("The extension library response was empty.");
                        continue;
                    }

                    succeededCount++;

                    foreach (var category in info.ExtensionCategories ?? new List<string>())
                    {
                        if (string.IsNullOrWhiteSpace(category))
                        {
                            continue;
                        }

                        var trimmed = category.Trim();
                        if (seenCategories.Add(trimmed))
                        {
                            categories.Add(trimmed);
                        }
                    }

                    foreach (var extension in info.ExtensionList ?? new List<CExtension>())
                    {
                        if (extension == null)
                        {
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(extension.Id))
                        {
                            extensions.Add(extension);
                            continue;
                        }

                        if (extensionIndices.TryGetValue(extension.Id, out var index))
                        {
                            extensions[index] = extension;
                        }
                        else
                        {
                            extensionIndices[extension.Id] = extensions.Count;
                            extensions.Add(extension);
                        }
                    }
                }
                catch (Exception ex)
                {
                    lastException = ex;
                }
            }

            if (succeededCount == 0)
            {
                if (lastException is HttpRequestException httpEx)
                {
                    ExceptionDispatchInfo.Capture(httpEx).Throw();
                }

                throw new HttpRequestException("Failed to fetch extension library from all configured sources.", lastException);
            }

            var merged = new CExtensionLibInfo
            {
                ExtensionCategories = categories,
                ExtensionList = extensions,
            };

            ExtensionInfo = merged;

            var cacheDirectory = Path.GetDirectoryName(CGeneralUtils.ExtensionLibraryCachePath);
            if (!string.IsNullOrEmpty(cacheDirectory))
            {
                Directory.CreateDirectory(cacheDirectory);
            }

            File.WriteAllText(CGeneralUtils.ExtensionLibraryCachePath, JsonConvert.SerializeObject(merged));
        }

        public void LoadCachedData()
        {
            var extensionLibraryJson = File.ReadAllText(CGeneralUtils.ExtensionLibraryCachePath);
            ExtensionInfo = JsonConvert.DeserializeObject<CExtensionLibInfo>(extensionLibraryJson);
        }
    }
}
