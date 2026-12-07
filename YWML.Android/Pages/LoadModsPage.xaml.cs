using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;
using YWML.Android.Services;
using YWML.Src.ConfigManager;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Install;
using YWML.Src.Loader.Archive;
using YWML.Src.Loader.DataClasses;
using YWML.Src.RemoteInstall;
using YWML.Src.Utils.GeneralUtils;
using YWML.Src.Updates;
using YWML.Src.Warnings;

namespace YWML.Android.Pages
{
    public partial class LoadModsPage : ContentPage
    {
        private readonly CAppState _state = CAppState.Current;
        private readonly CArchiveModImporter _importer = new(CGeneralUtils.ZipModsStagingDir);
        private readonly CUpdateFlow _updateFlow;
        private bool _compact;
        private bool _densityCheckPending;
        private bool _isHome;
        private int _expandedModIndex = -1;
        private SGameEntry? _selectedGame;
        private List<SExtensionOption> _extensionOptions = new();
        private SExtensionOption? _selectedExtensionOption;
        private bool _suppressUseExtensionChanged;
        private bool _suppressExtensionVariantChanged;

        public LoadModsPage()
        {
            InitializeComponent();

            _updateFlow = new CUpdateFlow(new CAndroidUpdatePlatform(this));

            ContentScroll.SizeChanged += (_, _) => CheckDensity();
            ContentStack.SizeChanged += (_, _) => CheckDensity();
        }

        private static Style IconButtonStyle => (Style)Application.Current!.Resources["IconButton"];
        private static Color CardSurface => (Color)Application.Current!.Resources["Secondary"];
        private static Color CardStroke => (Color)Application.Current!.Resources["Gray600"];

        private bool IsPluginMode => _selectedGame != null && _selectedGame.SupportsPlugin && UseExtensionCheckBox.IsChecked != true;

        protected override void OnAppearing()
        {
            base.OnAppearing();

            _isHome = true;

            if (_state.StartupError != null)
            {
                var error = _state.StartupError;
                _state.StartupError = null;
                _ = DisplayAlert("YWML", error, "OK");
            }

            RefreshGames();
            RenderMods();
            UpdateMode();

            _ = EnsureOnboardingAsync();
            _ = RunUpdateFlowAsync();
            _ = RefreshRemoteCatalogAsync();
        }

        protected override void OnDisappearing()
        {
            _isHome = false;
            base.OnDisappearing();
        }

        private async Task RunUpdateFlowAsync()
        {
            if (!_state.UpdateChecked)
            {
                _state.UpdateChecked = true;
                await _updateFlow.CheckAsync();
            }

            //Only prompt once the user is back on the home page.
            if (_isHome)
            {
                await _updateFlow.PresentPendingAsync();
            }
        }

        private async Task RefreshRemoteCatalogAsync()
        {
            if (_state.RemoteCatalogRefreshed)
            {
                return;
            }

            _state.RemoteCatalogRefreshed = true;
            await _state.GameCatalog.RefreshWithRemoteLibraryAsync();
            RebindSelectedGame();
            RefreshExtensionOverrideUi();
        }

        private async Task EnsureOnboardingAsync()
        {
            if (_state.UserFolder.IsSet || Preferences.Default.Get("onboarding_done", false))
            {
                return;
            }

            Preferences.Default.Set("onboarding_done", true);
            await Navigation.PushModalAsync(new OnboardingPage());
        }

        private void RefreshGames()
        {
            _state.GameCatalog.Refresh();

            if (_selectedGame != null)
            {
                RebindSelectedGame();
            }
            else
            {
                var entry = _state.GameCatalog.FindByDisplayName(CConfigManager.Cfg.LastUsedTargetGame);
                if (entry != null && !entry.IsDisableAutoInstall && !entry.RequiresExtensionInstall)
                {
                    _selectedGame = entry;
                }
            }

            SelectedGameLabel.Text = _selectedGame?.DisplayName ?? "Select target game...";
            RefreshExtensionOverrideUi();
        }

        private void RebindSelectedGame()
        {
            if (_selectedGame == null)
            {
                return;
            }

            _selectedGame = _state.GameCatalog.FindByDisplayName(_selectedGame.DisplayName) ?? _selectedGame;
            if (_selectedGame.RequiresExtensionInstall)
            {
                ClearGameSelection();
                return;
            }

            SelectedGameLabel.Text = _selectedGame.DisplayName;
        }

        private void UpdateMode()
        {
            var canLocal = _state.UserFolder.IsSet;
            LocalMode.IsEnabled = canLocal;

            if (!canLocal && (LocalMode.IsChecked || !RemoteMode.IsChecked))
            {
                RemoteMode.IsChecked = true;
            }
        }

        private void CheckDensity()
        {
            if (!_densityCheckPending || _compact)
            {
                return;
            }

            if (ContentScroll.Height <= 0 || ContentStack.Height <= 0)
            {
                return;
            }

            _densityCheckPending = false;

            if (ContentStack.Height > ContentScroll.Height)
            {
                _compact = true;
                Dispatcher.Dispatch(RenderMods);
            }
        }

        private void RenderMods()
        {
            ModList.Children.Clear();
            var entries = _state.ModList.Entries;

            ModsCountLabel.Text = entries.Count == 1 ? "(1 mod)" : $"({entries.Count} mods)";
            EmptyHintLabel.IsVisible = entries.Count == 0;

            if (_expandedModIndex >= entries.Count)
            {
                _expandedModIndex = -1;
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var index = i;
                var entry = entries[i];
                var showDetails = !_compact || index == _expandedModIndex;

                var nameLabel = new Label
                {
                    Text = entry.Project.DisplayName,
                    FontSize = 16,
                    FontAttributes = FontAttributes.Bold,
                    VerticalOptions = LayoutOptions.Center
                };

                if (_compact)
                {
                    var nameTap = new TapGestureRecognizer();
                    nameTap.Tapped += (_, _) => ToggleMod(index);
                    nameLabel.GestureRecognizers.Add(nameTap);
                }

                var up = new Button { Text = "\u25B2", IsEnabled = index > 0, Style = IconButtonStyle };
                up.Clicked += (_, _) => MoveMod(index, -1);
                var down = new Button { Text = "\u25BC", IsEnabled = index < entries.Count - 1, Style = IconButtonStyle };
                down.Clicked += (_, _) => MoveMod(index, 1);
                var remove = new Button { Text = "\u2715", Style = IconButtonStyle };
                remove.Clicked += (_, _) => RemoveMod(index);

                var controls = new HorizontalStackLayout { Spacing = 2, Children = { up, down, remove } };

                var header = new Grid
                {
                    ColumnDefinitions =
                    {
                        new ColumnDefinition(GridLength.Star),
                        new ColumnDefinition(GridLength.Auto)
                    }
                };
                header.Add(nameLabel, 0, 0);
                header.Add(controls, 1, 0);

                var content = new VerticalStackLayout { Spacing = 10 };
                content.Children.Add(header);

                if (showDetails)
                {
                    content.Children.Add(new Label
                    {
                        Text = $"by {entry.Project.DisplayAuthor} \u00B7 {entry.Project.DisplayVersion}",
                        FontSize = 12,
                        TextColor = Colors.Gray
                    });
                }

                ModList.Children.Add(new Border
                {
                    BackgroundColor = CardSurface,
                    Stroke = CardStroke,
                    StrokeThickness = 1,
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                    Padding = 14,
                    Content = content
                });
            }

            _densityCheckPending = true;
        }

        private void ToggleMod(int index)
        {
            if (!_compact)
            {
                return;
            }

            _expandedModIndex = _expandedModIndex == index ? -1 : index;
            RenderMods();
        }

        private void MoveMod(int index, int direction)
        {
            if (direction < 0)
            {
                if (_state.ModList.MoveUp(index))
                {
                    _expandedModIndex = index - 1;
                }
            }
            else
            {
                if (_state.ModList.MoveDown(index))
                {
                    _expandedModIndex = index + 1;
                }
            }

            RenderMods();
        }

        private void RemoveMod(int index)
        {
            if (index >= 0 && index < _state.ModList.Entries.Count)
            {
                var modPath = _state.ModList.Entries[index].Path;
                _state.ModList.RemoveAt(index);
                _importer.Remove(modPath);
            }

            _compact = false;
            _expandedModIndex = -1;
            RenderMods();
        }

        private async void OnAddMod(object? sender, EventArgs e)
        {
            try
            {
                var options = new PickOptions
                {
                    PickerTitle = "Select the mod archive",
                    FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.Android, new[] { "application/zip", "application/x-7z-compressed", "application/octet-stream" } }
                    })
                };

                var pick = await FilePicker.Default.PickAsync(options);
                if (pick == null) return;

                var cachePath = Path.Combine(FileSystem.CacheDirectory, Guid.NewGuid().ToString("N") + Path.GetExtension(pick.FileName));
                LoadingPage? loadingPage = null;
                var loadingPushed = false;

                (string ProjectPath, CYwmlProject Project) imported;
                try
                {
                    await using (var source = await pick.OpenReadAsync())
                    await using (var destination = File.Create(cachePath))
                    {
                        await source.CopyToAsync(destination);
                    }

                    loadingPage = new LoadingPage("LOADING ARCHIVE", $"Loading {pick.FileName}...");
                    await Navigation.PushModalAsync(loadingPage, false);
                    loadingPushed = true;

                    var progress = new Progress<int>(loadingPage.SetProgress);
                    imported = await Task.Run(() => _importer.Import(cachePath, progress));
                }
                finally
                {
                    if (loadingPushed)
                    {
                        await Navigation.PopModalAsync(false);
                    }

                    try
                    {
                        if (File.Exists(cachePath))
                        {
                            File.Delete(cachePath);
                        }
                    }
                    catch
                    {
                    }
                }

                var exeFsMode = await ResolveExeFsModeAsync(this, imported.ProjectPath);
                if (exeFsMode == null)
                {
                    _importer.Remove(imported.ProjectPath);
                    return;
                }

                _state.ModList.Add(imported.Project, imported.ProjectPath, exeFsMode.Value);
                _compact = false;
                RenderMods();
            }
            catch (Exception ex)
            {
                await DisplayAlert("YWML", ex.Message, "OK");
            }
        }

        private static async Task<SExeFsMode?> ResolveExeFsModeAsync(Page host, string modPath)
        {
            var warning = CWarningService.CheckExeFs(modPath);
            if (warning == null)
            {
                return SExeFsMode.ValidOnly;
            }

            return await ModWarningPage.ShowAsync(host, warning);
        }

        private async void OnSelectGame(object? sender, TappedEventArgs e)
        {
            var picked = await GamePickerPage.ShowAsync(this, _state.GameCatalog);
            if (picked == null)
            {
                return;
            }

            await SelectGameAsync(picked);
        }

        private async Task SelectGameAsync(SGameEntry game)
        {
            if (game.RequiresExtensionInstall)
            {
                var extension = game.AvailableExtensions.FirstOrDefault();
                if (extension == null)
                {
                    await DisplayAlert("YWML", "This game requires an extension that is not available to download right now.", "OK");
                    ClearGameSelection();
                    return;
                }

                var confirmed = await DisplayAlert(
                    "YWML",
                    $"\"{game.DisplayName}\" requires an extension to load mods, and it isn't installed yet.\n\nWould you like to install it now?",
                    "Install",
                    "Cancel");

                if (!confirmed)
                {
                    ClearGameSelection();
                    return;
                }

                var installed = await InstallExtensionWithLoadingPageAsync(extension);
                if (!installed)
                {
                    ClearGameSelection();
                    return;
                }

                _selectedGame = _state.GameCatalog.FindByDisplayName(game.DisplayName) ?? game;
            }
            else
            {
                _selectedGame = game;
            }

            _suppressUseExtensionChanged = true;
            UseExtensionCheckBox.IsChecked = false;
            _suppressUseExtensionChanged = false;
            _selectedExtensionOption = null;
            SelectedGameLabel.Text = _selectedGame.DisplayName;

            CConfigManager.Cfg.LastUsedTargetGame = _selectedGame.DisplayName;
            CConfigManager.UpdateConfig();

            RefreshExtensionOverrideUi();
            UpdateMode();
        }

        private void ClearGameSelection()
        {
            _selectedGame = null;
            SelectedGameLabel.Text = "Select target game...";
            SetUseExtension(false);
        }

        private async Task<bool> InstallExtensionWithLoadingPageAsync(CExtension extension)
        {
            var loadingPage = new LoadingPage("INSTALLING EXTENSION", "Downloading LZMA extension");
            await Navigation.PushModalAsync(loadingPage, false);

            string? error = null;
            try
            {
                var status = new Progress<string>(loadingPage.SetStatus);
                var percent = new Progress<int>(loadingPage.SetProgress);
                await extension.InstallAsync(status, percent, _state.ExtensionLibrary.InstalledList);
                _state.ExtensionLibrary.SaveInstalledList();
                _state.GameCatalog.Refresh();
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            finally
            {
                await Navigation.PopModalAsync(false);
            }

            if (error != null)
            {
                await DisplayAlert("YWML", $"Could not install the extension.\n\n{error}", "OK");
                return false;
            }

            return true;
        }

        private void OnUseExtensionLabelTapped(object? sender, TappedEventArgs e)
        {
            if (!UseExtensionCheckBox.IsEnabled)
            {
                return;
            }

            UseExtensionCheckBox.IsChecked = UseExtensionCheckBox.IsChecked != true;
        }

        private async void OnUseExtensionChanged(object? sender, CheckedChangedEventArgs e)
        {
            if (_suppressUseExtensionChanged)
            {
                return;
            }

            RefreshExtensionOverrideUi();
            UpdateMode();

            if (e.Value != true || _selectedGame?.SupportsPlugin != true)
            {
                return;
            }

            var options = BuildExtensionOptions(_selectedGame);
            if (options.Any(option => option.IsInstalled) || options.Count != 1)
            {
                return;
            }

            var option = options[0];
            if (option.LibraryExtension == null)
            {
                await DisplayAlert("YWML", "This extension is not available to download right now.", "OK");
                SetUseExtension(false);
                return;
            }

            var confirmed = await DisplayAlert(
                "YWML",
                $"\"{_selectedGame.DisplayName}\" needs the \"{option.Name}\" extension to load mods with FA.\n\nWould you like to install it now?",
                "Install",
                "Cancel");

            if (!confirmed)
            {
                SetUseExtension(false);
                return;
            }

            var installed = await InstallExtensionWithLoadingPageAsync(option.LibraryExtension);
            if (!installed)
            {
                SetUseExtension(false);
                return;
            }

            _selectedExtensionOption = option;
            RebindSelectedGame();
            RefreshExtensionOverrideUi();
            UpdateMode();
        }

        private async void OnExtensionVariantChanged(object? sender, EventArgs e)
        {
            if (_suppressExtensionVariantChanged)
            {
                return;
            }

            var index = ExtensionVariantPicker.SelectedIndex;
            if (index < 0 || index >= _extensionOptions.Count)
            {
                return;
            }

            var option = _extensionOptions[index];
            if (option.IsInstalled)
            {
                _selectedExtensionOption = option;
                UpdateMode();
                return;
            }

            if (option.LibraryExtension == null)
            {
                await DisplayAlert("YWML", "This extension is not available to download right now.", "OK");
                RevertExtensionSelection();
                return;
            }

            var confirmed = await DisplayAlert(
                "YWML",
                $"The \"{option.Name}\" extension isn't installed yet.\n\nWould you like to install it now?",
                "Install",
                "Cancel");

            if (!confirmed)
            {
                RevertExtensionSelection();
                return;
            }

            var installed = await InstallExtensionWithLoadingPageAsync(option.LibraryExtension);
            if (!installed)
            {
                RevertExtensionSelection();
                return;
            }

            _selectedExtensionOption = option;
            RebindSelectedGame();
            RefreshExtensionOverrideUi();
            UpdateMode();
        }

        private void RevertExtensionSelection()
        {
            RefreshExtensionOverrideUi();

            if (_extensionOptions.Any(option => option.IsInstalled))
            {
                UpdateMode();
                return;
            }

            SetUseExtension(false);
        }

        private void SetUseExtension(bool value)
        {
            _suppressUseExtensionChanged = true;
            UseExtensionCheckBox.IsChecked = value;
            _suppressUseExtensionChanged = false;
            RefreshExtensionOverrideUi();
            UpdateMode();
        }

        private void RefreshExtensionOverrideUi()
        {
            _suppressExtensionVariantChanged = true;
            try
            {
                var supportsPlugin = _selectedGame?.SupportsPlugin == true;
                ExtensionOverrideSection.IsVisible = supportsPlugin;
                _extensionOptions = supportsPlugin ? BuildExtensionOptions(_selectedGame!) : new List<SExtensionOption>();

                UseExtensionCheckBox.IsEnabled = _extensionOptions.Count > 0;
                UseExtensionLabel.TextColor = _extensionOptions.Count > 0 ? Colors.White : Colors.Gray;

                var useExtension = UseExtensionCheckBox.IsChecked == true;
                ExtensionVariantBorder.IsVisible = useExtension && _extensionOptions.Count > 0;

                ExtensionVariantPicker.Items.Clear();
                foreach (var option in _extensionOptions)
                {
                    ExtensionVariantPicker.Items.Add(option.IsInstalled ? option.Name : $"{option.Name} \u26A0");
                }

                if (!useExtension || _extensionOptions.Count == 0)
                {
                    ExtensionVariantPicker.SelectedIndex = -1;
                    _selectedExtensionOption = null;
                    return;
                }

                var installedOptions = _extensionOptions.Where(option => option.IsInstalled).ToList();
                if (installedOptions.Count == 0)
                {
                    ExtensionVariantPicker.SelectedIndex = -1;
                    _selectedExtensionOption = null;
                    return;
                }

                var target = installedOptions[0];
                if (_selectedExtensionOption != null)
                {
                    target = installedOptions.FirstOrDefault(option => string.Equals(option.Id, _selectedExtensionOption.Id, StringComparison.OrdinalIgnoreCase)) ?? target;
                }

                ExtensionVariantPicker.SelectedIndex = _extensionOptions.IndexOf(target);
                _selectedExtensionOption = target;
            }
            finally
            {
                _suppressExtensionVariantChanged = false;
            }
        }

        private static List<SExtensionOption> BuildExtensionOptions(SGameEntry game)
        {
            var options = new List<SExtensionOption>();
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var installed in game.InstalledExtensions)
            {
                if (!seenIds.Add(installed.Id))
                {
                    continue;
                }

                options.Add(new SExtensionOption
                {
                    Id = installed.Id,
                    Name = installed.Metadata.Name,
                    TitleId = installed.Metadata.TitleId,
                    FAName = installed.Metadata.FAName,
                    IsDisableAutoInstall = installed.Metadata.IsDisableAutoInstall,
                    IsInstalled = true,
                    LibraryExtension = game.AvailableExtensions.FirstOrDefault(ext => string.Equals(ext.Id, installed.Id, StringComparison.OrdinalIgnoreCase))
                });
            }

            foreach (var available in game.AvailableExtensions)
            {
                if (!seenIds.Add(available.Id))
                {
                    continue;
                }

                options.Add(new SExtensionOption
                {
                    Id = available.Id,
                    Name = available.Name,
                    TitleId = available.TitleId,
                    FAName = available.OgFAName,
                    IsDisableAutoInstall = available.IsDisableAutoInstall,
                    IsInstalled = false,
                    LibraryExtension = available
                });
            }

            return options;
        }

        private SInstalledExtensionEntry? GetActiveExtensionEntry()
        {
            if (_selectedGame == null)
            {
                return null;
            }

            if (!_selectedGame.SupportsPlugin)
            {
                return _selectedGame.InstalledExtensions.FirstOrDefault();
            }

            if (_selectedExtensionOption == null || !_selectedExtensionOption.IsInstalled)
            {
                return null;
            }

            return _selectedGame.InstalledExtensions
                .FirstOrDefault(entry => string.Equals(entry.Id, _selectedExtensionOption.Id, StringComparison.OrdinalIgnoreCase));
        }

        private async Task RunInstallAsync(Func<IProgress<string>, IProgress<int>, Task> install)
        {
            var loadingPage = new LoadingPage("INSTALLING MODS", "Preparing files...");
            await Navigation.PushModalAsync(loadingPage, false);

            string? error = null;
            try
            {
                var status = new Progress<string>(loadingPage.SetStatus);
                var percent = new Progress<int>(loadingPage.SetProgress);
                await install(status, percent);
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            finally
            {
                await Navigation.PopModalAsync(false);
            }

            await DisplayAlert("YWML", error ?? "Loaded all mods. Enjoy your game!", "OK");
        }

        private async void OnInstall(object? sender, EventArgs e)
        {
            if (_selectedGame == null)
            {
                await DisplayAlert("YWML", "Please select a target game.", "OK");
                return;
            }

            if (_state.ModList.Count == 0)
            {
                await DisplayAlert("YWML", "Please add at least one mod.", "OK");
                return;
            }

            var game = _selectedGame;
            var mods = _state.ModList.GetModsLeastToMostImportant();

            if (IsPluginMode)
            {
                IPluginModInstallTarget pluginTarget;
                if (RemoteMode.IsChecked)
                {
                    if (_state.FtpConnection == null)
                    {
                        await Navigation.PushModalAsync(new FtpSetupPage(game.TitleId));
                        return;
                    }

                    pluginTarget = new CFtpPluginInstallTarget(_state.FtpTransport, _state.FtpConnection.Value);
                }
                else
                {
                    if (!_state.UserFolder.IsSet)
                    {
                        await DisplayAlert("YWML", "Set your emulator User folder in Settings first.", "OK");
                        return;
                    }

                    var sdDestination = new SafInstallDestination(_state.UserFolder.TreeUri!, CUserFolderStore.SdmcRelativeRoot);
                    var exeFsDestination = new SafInstallDestination(_state.UserFolder.TreeUri!, CUserFolderStore.ExeFsRelativeRoot(game.TitleId));
                    pluginTarget = new CLocalPluginInstallTarget(sdDestination, exeFsDestination);
                }

                await RunInstallAsync((status, percent) =>
                    _state.Installer.InstallPluginAsync(game.TitleId, mods, pluginTarget, _state.PluginService, status, percent));
                return;
            }

            var extensionEntry = GetActiveExtensionEntry();
            if (extensionEntry == null)
            {
                await DisplayAlert("YWML", "Please select and install an FA extension for this game first.", "OK");
                return;
            }

            IModInstallTarget target;
            if (RemoteMode.IsChecked)
            {
                if (_state.FtpConnection == null)
                {
                    await Navigation.PushModalAsync(new FtpSetupPage(game.TitleId));
                    return;
                }

                var remoteRoot = CRemotePath.GetModded3dsRomfsRoot(game.TitleId);
                target = new CFtpInstallTarget(_state.FtpTransport, _state.FtpConnection.Value, remoteRoot);
            }
            else
            {
                if (!_state.UserFolder.IsSet)
                {
                    await DisplayAlert("YWML", "Set your emulator User folder in Settings first.", "OK");
                    return;
                }

                var installDestination = new SafInstallDestination(_state.UserFolder.TreeUri!, CUserFolderStore.ModsRelativeRoot(game.TitleId));
                target = new CLocalInstallTarget(installDestination);
            }

            var faToLoad = Path.Combine(CGeneralUtils.ExtensionInstallDirectory, extensionEntry.Id, "patchable.fa");

            await RunInstallAsync((status, percent) =>
                _state.Installer.InstallAsync(faToLoad, extensionEntry.Metadata.FAName, mods, target, status, percent));
        }

        private void OnModeChanged(object? sender, CheckedChangedEventArgs e) => UpdateMode();

        private sealed class SExtensionOption
        {
            public required string Id { get; init; }
            public required string Name { get; init; }
            public required string TitleId { get; init; }
            public required string FAName { get; init; }
            public required bool IsDisableAutoInstall { get; init; }
            public required bool IsInstalled { get; init; }
            public CExtension? LibraryExtension { get; init; }
        }
    }
}
