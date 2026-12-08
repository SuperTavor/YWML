using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using YWML.Src.ConfigManager;
using YWML.Src.ExtensionLibrary;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Install;
using YWML.Src.Install.DataClasses;
using YWML.Src.Loader;
using YWML.Src.Loader.Archive;
using YWML.Src.Loader.DataClasses;
using YWML.Src.Plugin;
using YWML.Src.RemoteInstall;
using YWML.Src.RemoteInstall.DataClasses;
using YWML.Src.Utils.GeneralUtils;
using YWML.Src.Warnings;
using YWML.Src.Warnings.DataClasses;

namespace YWML.Src.Forms.LoadForm
{
    public partial class LoadForm : Window
    {
        private const string PLUGIN_SD_ROOT_KEY = "__plugin_sd_root";
        private const string WRONG_STRUCT_MSG = "YWML project configuration exists (ywml.json), but is not structured correctly: ";
        private const string REMOTE_DISABLED_MSG = "Disabled for remote install";

        private readonly CGameCatalog _catalog = new();
        private readonly CPluginService _pluginService = new();
        private readonly CModList _modList = new();
        private readonly CInstallDirectoryStore _installDirectories = new(CGeneralUtils.DefaultInstallationDirectoriesPath);
        private readonly CArchiveModImporter _archiveImporter = new(CGeneralUtils.ZipModsStagingDir);
        private readonly CModInstaller _installer = new();
        private readonly IFtpTransport _ftpTransport = new CFtpTransport();
        private readonly FontFamily _installPathNormalFontFamily;
        private readonly double _installPathNormalFontSize;
        private readonly FontFamily _installPathItalicFontFamily = new("Consolas, SF Mono, Menlo, Liberation Mono, DejaVu Sans Mono, monospace");
        private SFtpConnectionInfo? _ftpConnectionInfo;
        private SGameEntry? _selectedGame;
        private SExtensionOption? _selectedExtensionOption;
        private bool _suppressInstallPathUpdate;
        private bool _installingExtension;
        private bool _suppressGameListSelection;
        private bool _suppressExtensionOptionSelection;
        private string _currentInstallStatus = "Installing...";

        public LoadForm()
        {
            InitializeComponent();

            gameSearchListBox.ItemTemplate = new FuncDataTemplate<SGameEntry>((game, _) => BuildGameListItem(game));
            extensionVariantComboBox.ItemTemplate = new FuncDataTemplate<SExtensionOption>((option, _) => BuildExtensionOptionItem(option));
            gamePickerPopup.PlacementTarget = gameSelectorBtn;

            RefreshModListButtonsState();
            Closing += LoadForm_FormClosing;
            Opened += LoadForm_Opened;

            _installPathNormalFontFamily = modInstallPathTextBox.FontFamily;
            _installPathNormalFontSize = modInstallPathTextBox.FontSize;

            _installDirectories.Load();

            if (CConfigManager.Cfg.LastUsedInstallMode == SInstallMode.Local)
            {
                localModeRadio.IsChecked = true;
            }
            else
            {
                remoteModeRadio.IsChecked = true;
            }

            _catalog.Refresh();
            RefreshGameListItems();
            RestoreLastTargetGame();
            UpdateInstallControlsForMode();
        }

        private bool IsRemoteMode => remoteModeRadio.IsChecked == true;

        private bool IsPluginMode => _selectedGame != null && _selectedGame.SupportsPlugin && useExtensionCheckBox.IsChecked != true;

        private async void LoadForm_Opened(object? sender, EventArgs e)
        {
            await _catalog.RefreshWithRemoteLibraryAsync();

            if (_selectedGame != null)
            {
                _selectedGame = _catalog.FindByDisplayName(_selectedGame.DisplayName) ?? _selectedGame;
            }

            RefreshGameListItems();
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();
        }

        private static Control BuildGameListItem(SGameEntry? game)
        {
            if (game == null)
            {
                return new TextBlock();
            }

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
            };

            panel.Children.Add(new TextBlock
            {
                Text = game.DisplayName,
                FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });

            if (game.RequiresExtensionInstall)
            {
                var warning = new TextBlock
                {
                    Text = "⚠",
                    Foreground = Brushes.Goldenrod,
                    FontWeight = FontWeight.Bold,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                ToolTip.SetTip(warning, "Extension not installed");
                panel.Children.Add(warning);
            }

            return panel;
        }

        private static Control BuildExtensionOptionItem(SExtensionOption? option)
        {
            if (option == null)
            {
                return new TextBlock();
            }

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
            };

            panel.Children.Add(new TextBlock
            {
                Text = option.Name,
                FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });

            if (!option.IsInstalled)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "⚠",
                    Foreground = Brushes.Goldenrod,
                    FontWeight = FontWeight.Bold,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            return panel;
        }

        private void RefreshModListButtonsState()
        {
            var selectedNode = modsTreeView.SelectedItem as TreeViewItem;
            int selectedIndex = selectedNode != null ? modsTreeView.Items.IndexOf(selectedNode) : -1;
            bool hasSelection = selectedIndex >= 0;

            removeSelectedModBtn.IsEnabled = hasSelection;
            moveUpSelectedModBtn.IsEnabled = hasSelection && selectedIndex > 0;
            moveDownSelectedModBtn.IsEnabled = hasSelection && selectedIndex < modsTreeView.Items.Count - 1;
        }

        public void LoadForm_FormClosing(object? sender, WindowClosingEventArgs e)
        {
            if (_installingExtension)
            {
                e.Cancel = true;
                return;
            }

            try
            {
                _installDirectories.Save();

                if (_selectedGame != null)
                {
                    CConfigManager.Cfg.LastUsedTargetGame = _selectedGame.DisplayName;
                }

                CConfigManager.Cfg.LastUsedInstallMode = IsRemoteMode ? SInstallMode.Remote : SInstallMode.Local;
                CConfigManager.UpdateConfig();
            }
            finally
            {
                _archiveImporter.Cleanup();
            }
        }

        private void RestoreLastTargetGame()
        {
            var lastName = CConfigManager.Cfg.LastUsedTargetGame;
            if (string.IsNullOrWhiteSpace(lastName))
            {
                return;
            }

            var entry = _catalog.FindByDisplayName(lastName);
            if (entry == null || entry.RequiresExtensionInstall)
            {
                return;
            }

            _selectedGame = entry;
            selectedGameText.Text = entry.DisplayName;
            RefreshExtensionOverrideUi();
        }

        private void gameSelectorBtn_Click(object? sender, RoutedEventArgs e)
        {
            gamePickerPopup.IsOpen = !gamePickerPopup.IsOpen;
        }

        private void gamePickerPopup_Opened(object? sender, EventArgs e)
        {
            gameSearchTextBox.Text = string.Empty;
            RefreshGameSearchResults();
            Dispatcher.UIThread.Post(() => gameSearchTextBox.Focus());
        }

        private void gameSearchTextBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            RefreshGameSearchResults();
        }

        private void RefreshGameSearchResults()
        {
            _suppressGameListSelection = true;
            gameSearchListBox.ItemsSource = _catalog.Search(gameSearchTextBox.Text);
            gameSearchListBox.SelectedItem = null;
            _suppressGameListSelection = false;
        }

        private async void gameSearchTextBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
            {
                return;
            }

            e.Handled = true;

            if (gameSearchListBox.ItemsSource is not IReadOnlyList<SGameEntry> results || results.Count == 0)
            {
                return;
            }

            gamePickerPopup.IsOpen = false;
            await SelectGameAsync(results[0]);
        }

        private async void gameSearchListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_suppressGameListSelection)
            {
                return;
            }

            if (gameSearchListBox.SelectedItem is not SGameEntry entry)
            {
                return;
            }

            gamePickerPopup.IsOpen = false;
            await SelectGameAsync(entry);
        }

        private void RefreshGameListItems()
        {
            _suppressGameListSelection = true;
            gameSearchListBox.ItemsSource = _catalog.Search(gameSearchTextBox.Text);
            gameSearchListBox.SelectedItem = null;
            _suppressGameListSelection = false;
        }

        private async Task SelectGameAsync(SGameEntry game)
        {
            if (game.RequiresExtensionInstall)
            {
                var extToInstall = game.AvailableExtensions.FirstOrDefault();
                if (extToInstall == null)
                {
                    await CUiUtils.ShowMessageAsync(this, "This game requires an extension that is not available to download right now.");
                    ClearGameSelection();
                    return;
                }

                var confirmed = await CUiUtils.ShowConfirmAsync(
                    this,
                    $"\"{game.DisplayName}\" requires an extension to load mods, and it isn't installed yet.\n\nWould you like to install it now?",
                    "YWML");

                if (!confirmed)
                {
                    ClearGameSelection();
                    return;
                }

                var installed = await InstallExtensionWithOverlayAsync(extToInstall);
                if (!installed)
                {
                    ClearGameSelection();
                    return;
                }

                _selectedGame = _catalog.FindByDisplayName(game.DisplayName) ?? game;
            }
            else
            {
                _selectedGame = game;
            }

            useExtensionCheckBox.IsChecked = false;
            _selectedExtensionOption = null;
            selectedGameText.Text = _selectedGame.DisplayName;
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();
        }

        private void ClearGameSelection()
        {
            _selectedGame = null;
            _selectedExtensionOption = null;
            selectedGameText.Text = "Select target game...";
            useExtensionCheckBox.IsChecked = false;
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();
        }

        private async Task<bool> InstallExtensionWithOverlayAsync(CExtension extension)
        {
            _installingExtension = true;
            mainContentGrid.IsEnabled = false;
            extensionInstallOverlay.IsVisible = true;
            overlayTitleLabel.Text = $"Installing {extension.Name}";
            overlayStatusLabel.Text = "Downloading LZMA extension";
            overlayProgressBar.Value = 0;
            overlayPercentLabel.Text = "0%";

            try
            {
                var status = new Progress<string>(message => overlayStatusLabel.Text = message);
                var percent = new Progress<int>(percentage =>
                {
                    overlayProgressBar.Value = percentage;
                    overlayPercentLabel.Text = $"{percentage}%";
                });

                await extension.InstallAsync(status, percent, _catalog.Library.InstalledList);
                _catalog.Library.SaveInstalledList();
                _catalog.Refresh();
                return true;
            }
            catch (Exception ex)
            {
                extensionInstallOverlay.IsVisible = false;
                mainContentGrid.IsEnabled = true;
                await CUiUtils.ShowMessageAsync(this, $"Could not install the extension.\n\n{ex.Message}");
                return false;
            }
            finally
            {
                _installingExtension = false;
                extensionInstallOverlay.IsVisible = false;
                mainContentGrid.IsEnabled = true;
            }
        }

        private void RefreshExtensionOverrideUi()
        {
            _suppressExtensionOptionSelection = true;
            try
            {
                var supportsPlugin = _selectedGame?.SupportsPlugin == true;
                var options = supportsPlugin ? BuildExtensionOptions(_selectedGame!) : [];

                extensionOverrideRow.IsVisible = supportsPlugin;
                useExtensionCheckBox.IsEnabled = options.Count > 0;
                ToolTip.SetTip(
                    useExtensionCheckBox,
                    options.Count == 0
                        ? "No FA extension is available for this game"
                        : "Use an FA extension instead of the modloader plugin");

                var useExtension = useExtensionCheckBox.IsChecked == true;
                extensionVariantComboBox.ItemsSource = options;
                extensionVariantComboBox.PlaceholderText = "Select an extension...";
                extensionVariantComboBox.IsVisible = useExtension && options.Count > 0;

                if (!useExtension || options.Count == 0)
                {
                    extensionVariantComboBox.SelectedIndex = -1;
                    _selectedExtensionOption = null;
                    return;
                }

                var installedOptions = options.Where(option => option.IsInstalled).ToList();
                if (installedOptions.Count == 0)
                {
                    extensionVariantComboBox.SelectedIndex = -1;
                    _selectedExtensionOption = null;
                    return;
                }

                var target = installedOptions[0];
                if (_selectedExtensionOption != null)
                {
                    target = installedOptions.FirstOrDefault(option => string.Equals(option.Id, _selectedExtensionOption.Id, StringComparison.OrdinalIgnoreCase)) ?? target;
                }

                extensionVariantComboBox.SelectedItem = target;
                _selectedExtensionOption = target;
            }
            finally
            {
                _suppressExtensionOptionSelection = false;
            }
        }

        private async void useExtensionCheckBox_IsCheckedChanged(object? sender, RoutedEventArgs e)
        {
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();

            if (useExtensionCheckBox.IsChecked != true || _selectedGame?.SupportsPlugin != true)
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
                await CUiUtils.ShowMessageAsync(this, "This extension is not available to download right now.");
                useExtensionCheckBox.IsChecked = false;
                return;
            }

            var confirmed = await CUiUtils.ShowConfirmAsync(
                this,
                $"\"{_selectedGame.DisplayName}\" needs the \"{option.Name}\" extension to load mods with FA.\n\nWould you like to install it now?",
                "YWML");

            if (!confirmed)
            {
                useExtensionCheckBox.IsChecked = false;
                return;
            }

            var installed = await InstallExtensionWithOverlayAsync(option.LibraryExtension);
            if (!installed)
            {
                useExtensionCheckBox.IsChecked = false;
                return;
            }

            _selectedExtensionOption = option;
            _selectedGame = _catalog.FindByDisplayName(_selectedGame.DisplayName) ?? _selectedGame;
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();
        }

        private async void extensionVariantComboBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (_suppressExtensionOptionSelection)
            {
                return;
            }

            if (extensionVariantComboBox.SelectedItem is not SExtensionOption option)
            {
                return;
            }

            if (option.IsInstalled)
            {
                _selectedExtensionOption = option;
                UpdateInstallControlsForMode();
                return;
            }

            if (option.LibraryExtension == null)
            {
                await CUiUtils.ShowMessageAsync(this, "This extension is not available to download right now.");
                RevertExtensionSelection();
                return;
            }

            var confirmed = await CUiUtils.ShowConfirmAsync(
                this,
                $"The \"{option.Name}\" extension isn't installed yet.\n\nWould you like to install it now?",
                "YWML");

            if (!confirmed)
            {
                RevertExtensionSelection();
                return;
            }

            var installed = await InstallExtensionWithOverlayAsync(option.LibraryExtension);
            if (!installed)
            {
                RevertExtensionSelection();
                return;
            }

            if (_selectedGame != null)
            {
                _selectedGame = _catalog.FindByDisplayName(_selectedGame.DisplayName) ?? _selectedGame;
            }

            _selectedExtensionOption = option;
            RefreshExtensionOverrideUi();
            UpdateInstallControlsForMode();
        }

        private void RevertExtensionSelection()
        {
            var options = _selectedGame?.SupportsPlugin == true ? BuildExtensionOptions(_selectedGame) : [];
            var installedOptions = options.Where(option => option.IsInstalled).ToList();

            _suppressExtensionOptionSelection = true;
            if (installedOptions.Count == 0)
            {
                extensionVariantComboBox.SelectedIndex = -1;
                _selectedExtensionOption = null;
            }
            else
            {
                extensionVariantComboBox.SelectedItem = installedOptions[0];
                _selectedExtensionOption = installedOptions[0];
            }
            _suppressExtensionOptionSelection = false;

            if (installedOptions.Count == 0)
            {
                useExtensionCheckBox.IsChecked = false;
                return;
            }

            UpdateInstallControlsForMode();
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
                    LibraryExtension = game.AvailableExtensions.FirstOrDefault(ext => string.Equals(ext.Id, installed.Id, StringComparison.OrdinalIgnoreCase)),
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
                    LibraryExtension = available,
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

            return _selectedGame.InstalledExtensions.FirstOrDefault(entry => string.Equals(entry.Id, _selectedExtensionOption.Id, StringComparison.OrdinalIgnoreCase));
        }

        private string? GetActiveDirectoryKey()
        {
            return IsPluginMode ? PLUGIN_SD_ROOT_KEY : GetActiveExtensionEntry()?.Id;
        }

        private void installModeRadio_CheckedChanged(object? sender, RoutedEventArgs e)
        {
            UpdateInstallControlsForMode();
        }

        private void UpdateInstallControlsForMode()
        {
            var pluginMode = IsPluginMode;
            var autoDetectDisabledForGame = _selectedGame != null && !pluginMode && _selectedGame.IsDisableAutoInstall;

            remoteModeRadio.IsEnabled = !autoDetectDisabledForGame;
            if (autoDetectDisabledForGame && IsRemoteMode)
            {
                localModeRadio.IsChecked = true;
            }

            var isRemote = IsRemoteMode;

            browseBtn.IsEnabled = !isRemote;
            autoInstallDirBtn.IsEnabled = !isRemote && !autoDetectDisabledForGame;
            modInstallPathTextBox.IsEnabled = !isRemote;

            modInstallPathTextBox.PlaceholderText = pluginMode
                ? "SD card root or emulator sdmc folder will appear here..."
                : "Local mod install path will appear here...";

            _suppressInstallPathUpdate = true;
            if (isRemote)
            {
                modInstallPathTextBox.FontFamily = _installPathItalicFontFamily;
                modInstallPathTextBox.FontSize = 11;
                modInstallPathTextBox.FontStyle = FontStyle.Italic;
                modInstallPathTextBox.Foreground = Brushes.Gray;
                modInstallPathTextBox.Text = REMOTE_DISABLED_MSG;
            }
            else
            {
                modInstallPathTextBox.FontFamily = _installPathNormalFontFamily;
                modInstallPathTextBox.FontSize = _installPathNormalFontSize;
                modInstallPathTextBox.FontStyle = FontStyle.Normal;
                modInstallPathTextBox.ClearValue(TextBox.ForegroundProperty);
                modInstallPathTextBox.Text = GetSelectedInstallDir();
            }
            _suppressInstallPathUpdate = false;
        }

        private string GetSelectedInstallDir()
        {
            var id = GetActiveDirectoryKey();
            return id != null ? _installDirectories.Get(id) ?? string.Empty : string.Empty;
        }

        private void SetLocalInstallDir(string path)
        {
            var id = GetActiveDirectoryKey();
            if (id != null)
            {
                _installDirectories.Set(id, path);
            }

            _suppressInstallPathUpdate = true;
            modInstallPathTextBox.Text = path;
            _suppressInstallPathUpdate = false;
        }

        private async void browseBtn_Click(object? sender, RoutedEventArgs e)
        {
            var title = IsPluginMode
                ? "Select your 3DS microSD root or emulator sdmc folder"
                : "Select the folder you want to install your mods to";

            var selFolder = await CUiUtils.ChooseFolderAsync(this, title);
            if (selFolder == null) return;
            SetLocalInstallDir(selFolder);
        }

        private void SetInstallingState(bool installing)
        {
            installBtn.IsEnabled = !installing;
            installBtn.Content = installing ? "Installing..." : "INSTALL MODS";
        }

        private void addModBtn_Click(object? sender, RoutedEventArgs e)
        {
            modsTreeView.SelectedItem = null;
            RefreshModListButtonsState();
        }

        private void removeSelectedModBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (modsTreeView.SelectedItem is not TreeViewItem node) return;

            int index = modsTreeView.Items.IndexOf(node);
            if (index < 0) return;

            var modPath = _modList.Entries[index].Path;
            _modList.RemoveAt(index);
            _archiveImporter.Remove(modPath);
            modsTreeView.Items.RemoveAt(index);
            modsTreeView.SelectedItem = null;
            RefreshModListButtonsState();
        }

        private async void installBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (modsTreeView.Items.Count == 0)
            {
                await CUiUtils.ShowMessageAsync(this, "Please add at least one mod to the list to begin patching.");
                return;
            }

            if (_selectedGame == null)
            {
                await CUiUtils.ShowMessageAsync(this, "Please select a target game.");
                return;
            }

            var game = _selectedGame;
            var mods = _modList.GetModsLeastToMostImportant();

            var status = new Progress<string>(message =>
            {
                _currentInstallStatus = message;
                installBtn.Content = message;
            });
            var percent = new Progress<int>(percentage => installBtn.Content = $"{_currentInstallStatus} {percentage}%");

            if (IsPluginMode)
            {
                IPluginModInstallTarget pluginTarget;
                if (IsRemoteMode)
                {
                    if (_ftpConnectionInfo == null)
                    {
                        var connectionForm = new FtpConnectionForm(game.TitleId, _ftpConnectionInfo, isPluginMode: true);
                        if (await connectionForm.ShowDialog<bool>(this) != true || connectionForm.ConnectionInfo == null)
                        {
                            return;
                        }
                        _ftpConnectionInfo = connectionForm.ConnectionInfo;
                    }

                    pluginTarget = new CFtpPluginInstallTarget(_ftpTransport, _ftpConnectionInfo.Value);
                }
                else
                {
                    var sdRoot = _installDirectories.Get(PLUGIN_SD_ROOT_KEY);
                    if (string.IsNullOrWhiteSpace(sdRoot))
                    {
                        await CUiUtils.ShowMessageAsync(this, "Please select your 3DS microSD root or emulator sdmc folder.");
                        return;
                    }

                    IInstallDestination? exeFsDestination = null;
                    var trimmedRoot = Path.TrimEndingDirectorySeparator(sdRoot);
                    if (Path.GetFileName(trimmedRoot).Equals("sdmc", StringComparison.OrdinalIgnoreCase))
                    {
                        var emuRoot = Path.GetDirectoryName(trimmedRoot);
                        if (!string.IsNullOrEmpty(emuRoot))
                        {
                            exeFsDestination = new FileSystemInstallDestination(Path.Combine(emuRoot, "load", "mods", game.TitleId));
                        }
                    }

                    pluginTarget = new CLocalPluginInstallTarget(new FileSystemInstallDestination(sdRoot), exeFsDestination);
                }

                SetInstallingState(true);
                try
                {
                    await _installer.InstallPluginAsync(game.TitleId, mods, pluginTarget, _pluginService, status, percent);
                    await CUiUtils.ShowMessageAsync(this, "Loaded all mods. Enjoy your game!");
                }
                catch (Exception ex)
                {
                    await CUiUtils.ShowMessageAsync(this, $"Error while installing mods:\n\n{ex.Message}");
                }
                finally
                {
                    SetInstallingState(false);
                }
                return;
            }

            var extensionEntry = GetActiveExtensionEntry();
            if (extensionEntry == null)
            {
                await CUiUtils.ShowMessageAsync(this, "Please select and install an FA extension for this game first.");
                return;
            }

            IModInstallTarget target;
            if (IsRemoteMode)
            {
                if (_ftpConnectionInfo == null)
                {
                    var connectionForm = new FtpConnectionForm(game.TitleId, _ftpConnectionInfo, isPluginMode: false);
                    if (await connectionForm.ShowDialog<bool>(this) != true || connectionForm.ConnectionInfo == null)
                    {
                        return;
                    }
                    _ftpConnectionInfo = connectionForm.ConnectionInfo;
                }

                var remoteRoot = CRemotePath.GetModded3dsRomfsRoot(game.TitleId);
                target = new CFtpInstallTarget(_ftpTransport, _ftpConnectionInfo.Value, remoteRoot);
            }
            else
            {
                var localDir = _installDirectories.Get(extensionEntry.Id);
                if (string.IsNullOrWhiteSpace(localDir))
                {
                    await CUiUtils.ShowMessageAsync(this, "Please select a mod installation directory.");
                    return;
                }

                if (!localDir.Contains(game.TitleId, StringComparison.OrdinalIgnoreCase))
                {
                    var confirmed = await CUiUtils.ShowConfirmAsync(
                        this,
                        "Your selected mod installation directory DOES NOT contain your selected game's title ID.\nThis likely means this folder is NOT the correct mod installation directory. \n\nIf you are aware of this and know what you are doing, Continue. Else, Fix it.\n\nWould you like to continue?",
                        "YWML",
                        defaultNo: true);

                    if (!confirmed)
                    {
                        return;
                    }
                }

                target = new CLocalInstallTarget(new FileSystemInstallDestination(localDir));
            }

            var faToLoad = Path.Combine(CGeneralUtils.ExtensionInstallDirectory, extensionEntry.Id, "patchable.fa");

            SetInstallingState(true);
            try
            {
                await _installer.InstallAsync(faToLoad, extensionEntry.Metadata.FAName, mods, target, status, percent);
                await CUiUtils.ShowMessageAsync(this, "Loaded all mods. Enjoy your game!");
            }
            catch (Exception ex)
            {
                await CUiUtils.ShowMessageAsync(this, $"Error while installing mods:\n\n{ex.Message}");
            }
            finally
            {
                SetInstallingState(false);
            }
        }

        private void moveUpSelectedModBtn_Click(object? sender, RoutedEventArgs e)
        {
            MoveSelectedNodePosition(true);
        }

        private void moveDownSelectedModBtn_Click(object? sender, RoutedEventArgs e)
        {
            MoveSelectedNodePosition(false);
        }

        private void MoveSelectedNodePosition(bool isMoveUp)
        {
            if (modsTreeView.SelectedItem is not TreeViewItem node) return;

            int index = modsTreeView.Items.IndexOf(node);
            int count = modsTreeView.Items.Count;

            bool canMoveUp = isMoveUp && index > 0;
            bool canMoveDown = !isMoveUp && index < count - 1;

            if (canMoveUp || canMoveDown)
            {
                modsTreeView.Items.Remove(node);
                modsTreeView.Items.Insert(isMoveUp ? index - 1 : index + 1, node);

                if (isMoveUp)
                {
                    _modList.MoveUp(index);
                }
                else
                {
                    _modList.MoveDown(index);
                }
            }

            modsTreeView.Focus();
            modsTreeView.SelectedItem = node;
            node.BringIntoView();
            RefreshModListButtonsState();
        }

        private void modInstallPathTextBox_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (_suppressInstallPathUpdate) return;
            if (IsRemoteMode) return;

            var id = GetActiveDirectoryKey();
            if (id == null) return;
            _installDirectories.Set(id, modInstallPathTextBox.Text ?? string.Empty);
        }

        private async void addByFolderItem_Click(object? sender, RoutedEventArgs e)
        {
            var selectedPaths = await CUiUtils.ChooseFoldersAsync(this, "Select the mod folder(s) you want to add");
            if (selectedPaths.Count == 0)
            {
                return;
            }

            var errors = new List<(string Name, string Message)>();

            foreach (var selectedPath in selectedPaths)
            {
                try
                {
                    var project = CYwmlProjectReader.Read(selectedPath);
                    var exeFsMode = await ResolveExeFsModeAsync(selectedPath, selectedPaths.Count > 1 ? project.DisplayName : null);
                    if (exeFsMode == null)
                    {
                        continue;
                    }

                    AddModToTree(project, selectedPath, exeFsMode.Value);
                }
                catch (FileNotFoundException)
                {
                    errors.Add((
                        GetFolderName(selectedPath),
                        "Invalid YWML project: make sure you have a project configuration file (ywml.json)"));
                }
                catch (InvalidDataException ex)
                {
                    errors.Add((GetFolderName(selectedPath), WRONG_STRUCT_MSG + ex.Message));
                }
            }

            if (errors.Count > 0)
            {
                await CUiUtils.ShowMessageAsync(this, BuildErrorsMessage("mod folder", selectedPaths.Count, errors));
            }
        }

        private async void addByArchiveItem_Click(object? sender, RoutedEventArgs e)
        {
            var archivePaths = await CUiUtils.ChooseArchiveFilesAsync(this, "Select the mod archive(s) you want to add");
            if (archivePaths.Count == 0)
            {
                return;
            }

            var importedMods = new List<(string ProjectPath, CYwmlProject Project)>();
            var errors = new List<(string Name, string Message)>();

            var loadingForm = new ArchiveLoadingForm();
            loadingForm.Show(this);
            IsEnabled = false;

            try
            {
                var progress = new Progress<int>(loadingForm.SetProgress);

                for (int i = 0; i < archivePaths.Count; i++)
                {
                    var archivePath = archivePaths[i];
                    var fileName = Path.GetFileName(archivePath);
                    loadingForm.SetStatus(archivePaths.Count == 1
                        ? $"Loading {fileName}..."
                        : $"Loading ({i + 1}/{archivePaths.Count}) {fileName}...");
                    loadingForm.SetProgress(0);

                    try
                    {
                        var imported = await Task.Run(() => _archiveImporter.Import(archivePath, progress));
                        importedMods.Add(imported);
                    }
                    catch (NotSupportedException ex)
                    {
                        errors.Add((fileName, ex.Message));
                    }
                    catch (FileNotFoundException)
                    {
                        errors.Add((fileName, WRONG_STRUCT_MSG + "ywml.json was not found after extraction"));
                    }
                    catch (InvalidDataException ex)
                    {
                        errors.Add((fileName, $"Invalid YWML project archive:\n\n{ex.Message}"));
                    }
                    catch (Exception ex)
                    {
                        errors.Add((fileName, $"Could not read the archive:\n\n{ex.Message}"));
                    }
                }
            }
            finally
            {
                IsEnabled = true;
                loadingForm.Close();
            }

            foreach (var imported in importedMods)
            {
                var exeFsMode = await ResolveExeFsModeAsync(imported.ProjectPath, archivePaths.Count > 1 ? imported.Project.DisplayName : null);
                if (exeFsMode == null)
                {
                    _archiveImporter.Remove(imported.ProjectPath);
                    continue;
                }

                AddModToTree(imported.Project, imported.ProjectPath, exeFsMode.Value);
            }

            if (errors.Count > 0)
            {
                await CUiUtils.ShowMessageAsync(this, BuildErrorsMessage("mod archive", archivePaths.Count, errors));
            }
        }

        private static string GetFolderName(string path)
        {
            var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            return string.IsNullOrEmpty(name) ? path : name;
        }

        private static string BuildErrorsMessage(string subject, int selectedCount, List<(string Name, string Message)> errors)
        {
            if (selectedCount == 1)
            {
                return errors[0].Message;
            }

            var details = string.Join("\n\n", errors.Select(error => $"{error.Name}: {error.Message}"));
            return $"Could not add the following {subject}s:\n\n{details}";
        }

        private async Task<SExeFsMode?> ResolveExeFsModeAsync(string modPath, string? modName = null)
        {
            var warning = CWarningService.CheckExeFs(modPath);
            if (warning == null)
            {
                return SExeFsMode.ValidOnly;
            }

            if (!string.IsNullOrWhiteSpace(modName))
            {
                warning = new SModWarning(warning.Title, $"{modName}\n\n{warning.Message}");
            }

            return await ModWarningForm.ShowChoiceAsync(this, warning);
        }

        private void AddModToTree(CYwmlProject project, string projectPath, SExeFsMode exeFsMode)
        {
            _modList.Add(project, projectPath, exeFsMode);
            var node = new TreeViewItem { Header = $"{project.Name}" };
            ToolTip.SetTip(node, $"{project.Author}, {project.Version}");
            modsTreeView.Items.Add(node);
            modsTreeView.SelectedItem = null;
            RefreshModListButtonsState();
        }

        private async void autoInstallDirBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (_selectedGame == null)
            {
                await CUiUtils.ShowMessageAsync(this, "You must select a target game to generate an installation dir");
                return;
            }

            var f = new AutoInstallDirForm(_selectedGame.TitleId, isPluginMode: IsPluginMode);
            await f.ShowDialog(this);

            if (f.GeneratedInstallPath != null)
            {
                SetLocalInstallDir(f.GeneratedInstallPath);
            }
        }

        private void modsTreeView_AfterSelect(object? sender, SelectionChangedEventArgs e)
        {
            RefreshModListButtonsState();
        }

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
