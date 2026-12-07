using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Plugin;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.ExtensionLibrary
{
    public class CGameCatalog
    {
        private readonly CExtensionLibrary _library;
        private readonly List<SGameEntry> _games = new();

        public CGameCatalog(CExtensionLibrary? library = null)
        {
            _library = library ?? new CExtensionLibrary();
        }

        public CExtensionLibrary Library => _library;

        public IReadOnlyList<SGameEntry> Games => _games;

        public void Refresh(bool loadCachedLibrary = true)
        {
            _library.LoadInstalledList();

            if (loadCachedLibrary && _library.ExtensionInfo?.ExtensionList == null && File.Exists(CGeneralUtils.ExtensionLibraryCachePath))
            {
                TryLoadCachedLibrary();
            }

            RebuildEntries();
        }

        public async Task RefreshWithRemoteLibraryAsync(HttpMessageHandler? handler = null)
        {
            _library.LoadInstalledList();

            try
            {
                await Task.Run(() => _library.FetchData(handler));
            }
            catch
            {
                if (File.Exists(CGeneralUtils.ExtensionLibraryCachePath))
                {
                    TryLoadCachedLibrary();
                }
            }

            RebuildEntries();
        }

        private void TryLoadCachedLibrary()
        {
            try
            {
                _library.LoadCachedData();
            }
            catch
            {
            }
        }

        public IReadOnlyList<SGameEntry> Search(string? query, bool includeDisabledAutoInstall = true)
        {
            var filtered = _games
                .Where(game => includeDisabledAutoInstall || !game.IsDisableAutoInstall)
                .ToList();

            if (string.IsNullOrWhiteSpace(query))
            {
                return filtered;
            }

            var tokens = query
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeSearchText)
                .Where(token => token.Length > 0)
                .ToList();

            if (tokens.Count == 0)
            {
                return filtered;
            }

            return filtered
                .Where(game => tokens.All(token => MatchesToken(game, token)))
                .ToList();
        }

        private static string NormalizeSearchText(string value)
        {
            return value.ToLowerInvariant().Replace("-", string.Empty).Replace("youkai", "yokai");
        }

        private static bool MatchesToken(SGameEntry game, string normalizedToken)
        {
            if (Contains(game.DisplayName, normalizedToken) || Contains(game.TitleId, normalizedToken) || Contains(game.Region, normalizedToken))
            {
                return true;
            }

            if (game.AvailableExtensions.Any(ext => Contains(ext.Name, normalizedToken)))
            {
                return true;
            }

            return game.InstalledExtensions.Any(inst => Contains(inst.Metadata.Name, normalizedToken));
        }

        private static bool Contains(string? value, string normalizedToken)
        {
            return value != null && NormalizeSearchText(value).Contains(normalizedToken, StringComparison.Ordinal);
        }

        public SGameEntry? FindByDisplayName(string? displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return null;
            }

            return _games.FirstOrDefault(game => string.Equals(game.DisplayName, displayName, StringComparison.OrdinalIgnoreCase));
        }

        public SGameEntry? FindByTitleId(string? titleId)
        {
            if (string.IsNullOrWhiteSpace(titleId))
            {
                return null;
            }

            return _games.FirstOrDefault(game => string.Equals(game.TitleId, titleId, StringComparison.OrdinalIgnoreCase));
        }

        private void RebuildEntries()
        {
            _games.Clear();

            var availableExtensions = _library.ExtensionInfo?.ExtensionList;

            foreach (var pluginGame in CPluginCatalog.Games)
            {
                _games.Add(new SGameEntry
                {
                    DisplayName = pluginGame.DisplayName,
                    TitleId = pluginGame.TitleId,
                    Region = pluginGame.Region,
                    SupportsPlugin = true,
                    IsDisableAutoInstall = false,
                    InstalledExtensions = BuildInstalledExtensions(pluginGame.TitleId),
                    AvailableExtensions = BuildAvailableExtensions(availableExtensions, pluginGame.TitleId)
                });
            }

            var addedExtensionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (id, metadata) in _library.InstalledList)
            {
                if (CPluginCatalog.IsSupported(metadata.TitleId) || !addedExtensionIds.Add(id))
                {
                    continue;
                }

                var matchingExtension = availableExtensions?.FirstOrDefault(ext => string.Equals(ext.Id, id, StringComparison.OrdinalIgnoreCase));

                _games.Add(new SGameEntry
                {
                    DisplayName = metadata.Name,
                    TitleId = metadata.TitleId,
                    Region = null,
                    SupportsPlugin = false,
                    IsDisableAutoInstall = metadata.IsDisableAutoInstall,
                    InstalledExtensions = [new SInstalledExtensionEntry { Id = id, Metadata = metadata }],
                    AvailableExtensions = matchingExtension != null ? [matchingExtension] : []
                });
            }

            if (availableExtensions == null)
            {
                return;
            }

            foreach (var extension in availableExtensions)
            {
                if (CPluginCatalog.IsSupported(extension.TitleId) || (!string.IsNullOrWhiteSpace(extension.Id) && !addedExtensionIds.Add(extension.Id)))
                {
                    continue;
                }

                _games.Add(new SGameEntry
                {
                    DisplayName = extension.Name,
                    TitleId = extension.TitleId,
                    Region = null,
                    SupportsPlugin = false,
                    IsDisableAutoInstall = extension.IsDisableAutoInstall,
                    InstalledExtensions = [],
                    AvailableExtensions = [extension]
                });
            }
        }

        private IReadOnlyList<SInstalledExtensionEntry> BuildInstalledExtensions(string titleId)
        {
            return _library.InstalledList
                .Where(pair => string.Equals(pair.Value.TitleId, titleId, StringComparison.OrdinalIgnoreCase))
                .Select(pair => new SInstalledExtensionEntry { Id = pair.Key, Metadata = pair.Value })
                .ToList();
        }

        private static IReadOnlyList<CExtension> BuildAvailableExtensions(List<CExtension>? availableExtensions, string titleId)
        {
            if (availableExtensions == null)
            {
                return [];
            }

            return availableExtensions
                .Where(ext => string.Equals(ext.TitleId, titleId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }
}
