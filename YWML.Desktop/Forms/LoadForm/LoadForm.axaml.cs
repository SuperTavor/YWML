using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Media;
using YWML.Src.ConfigManager;
using YWML.Src.ExtensionLibrary;
using YWML.Src.Install;
using YWML.Src.Install.DataClasses;
using YWML.Src.Loader;
using YWML.Src.Loader.Archive;
using YWML.Src.Loader.DataClasses;
using YWML.Src.RemoteInstall;
using YWML.Src.RemoteInstall.DataClasses;
using YWML.Src.Utils.GeneralUtils;
using YWML.Src.Warnings;

namespace YWML.Src.Forms.LoadForm
{
    public partial class LoadForm : Window
    {
        private readonly CInstalledGameCatalog _catalog = new();
        private readonly CModList _modList = new();
        private readonly CInstallDirectoryStore _installDirectories = new(CGeneralUtils.DefaultInstallationDirectoriesPath);
        private readonly CArchiveModImporter _archiveImporter = new(CGeneralUtils.ZipModsStagingDir);
        private readonly CModInstaller _installer = new();
        private readonly IFtpTransport _ftpTransport = new CFtpTransport();
        private SFtpConnectionInfo? _ftpConnectionInfo;
        private readonly FontFamily _installPathNormalFontFamily;
        private readonly double _installPathNormalFontSize;
        private readonly FontFamily _installPathItalicFontFamily = new("Consolas, SF Mono, Menlo, Liberation Mono, DejaVu Sans Mono, monospace");
        private bool _suppressInstallPathUpdate;
        private string? _lastSelectedGameName;
        private const string WRONG_STRUCT_MSG = "YWML project configuration exists (ywml.json), but is not structured correctly: ";
        private const string ADD_GAME_ITEM = "Can't find your game/region? Add it from here";
        private const string REMOTE_DISABLED_MSG = "Disabled for remote install";

        public LoadForm()
        {
            InitializeComponent();
            extensionComboBox.ItemTemplate = new FuncDataTemplate<string>((text, _) =>
            {
                var isAddItem = text == ADD_GAME_ITEM;
                var tb = new TextBlock
                {
                    Text = text ?? string.Empty,
                    FontWeight = isAddItem ? FontWeight.Bold : FontWeight.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                if (isAddItem)
                {
                    tb.Foreground = Brushes.DeepSkyBlue;
                }
                return tb;
            });

            RefreshModListButtonsState();
            this.Closing += LoadForm_FormClosing;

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

            RefreshInstalledExtensions();
            RestoreLastTargetGame();
            UpdateInstallControlsForMode();
        }

        private bool IsRemoteMode => remoteModeRadio.IsChecked == true;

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
            _installDirectories.Save();

            if (extensionComboBox.SelectedItem is string selectedGame)
            {
                CConfigManager.Cfg.LastUsedTargetGame = selectedGame;
            }

            CConfigManager.Cfg.LastUsedInstallMode = IsRemoteMode ? SInstallMode.Remote : SInstallMode.Local;
            CConfigManager.UpdateConfig();

            _archiveImporter.Cleanup();
        }

        private void RestoreLastTargetGame()
        {
            var lastName = CConfigManager.Cfg.LastUsedTargetGame;
            if (!string.IsNullOrWhiteSpace(lastName) && extensionComboBox.Items.Contains(lastName))
            {
                extensionComboBox.SelectedItem = lastName;
                _lastSelectedGameName = lastName;
            }
        }

        private void installModeRadio_CheckedChanged(object? sender, RoutedEventArgs e)
        {
            UpdateInstallControlsForMode();
        }

        private void UpdateInstallControlsForMode()
        {
            var isRemote = IsRemoteMode;
            var selectedExt = _catalog.Get(extensionComboBox.SelectedItem as string);
            var autoDetectDisabledForGame = selectedExt != null && selectedExt.IsDisableAutoInstall;

            remoteModeRadio.IsEnabled = !autoDetectDisabledForGame;
            if (autoDetectDisabledForGame && IsRemoteMode)
            {
                localModeRadio.IsChecked = true;
            }

            browseBtn.IsEnabled = !isRemote;
            autoInstallDirBtn.IsEnabled = !isRemote && !autoDetectDisabledForGame;
            modInstallPathTextBox.IsEnabled = !isRemote;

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
            var id = _catalog.GetId(extensionComboBox.SelectedItem as string);
            return id != null ? _installDirectories.Get(id) ?? string.Empty : string.Empty;
        }

        private void SetLocalInstallDir(string path)
        {
            var id = _catalog.GetId(extensionComboBox.SelectedItem as string);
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
            var selFolder = await CUiUtils.ChooseFolderAsync(this, "Select the folder you want to install your mods to");
            if (selFolder == null) return;
            SetLocalInstallDir(selFolder);
        }

        private void SetInstallingState(bool installing)
        {
            installBtn.IsEnabled = !installing;
            installBtn.Content = installing ? "Installing..." : "INSTALL MODS";
        }

        private void RefreshInstalledExtensions()
        {
            var previouslySelected = extensionComboBox.SelectedItem as string;

            _catalog.Refresh();
            extensionComboBox.Items.Clear();

            foreach (var name in _catalog.Names)
            {
                extensionComboBox.Items.Add(name);
            }

            extensionComboBox.Items.Add(ADD_GAME_ITEM);

            if (previouslySelected != null
                && previouslySelected != ADD_GAME_ITEM
                && extensionComboBox.Items.Contains(previouslySelected))
            {
                extensionComboBox.SelectedItem = previouslySelected;
            }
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

            _modList.RemoveAt(index);
            modsTreeView.Items.RemoveAt(index);
            modsTreeView.SelectedItem = null;
            RefreshModListButtonsState();
        }

        private async void extensionComboBox_SelectedIndexChanged(object? sender, SelectionChangedEventArgs e)
        {
            var selectedName = extensionComboBox.SelectedItem as string;

            if (selectedName == ADD_GAME_ITEM)
            {
                extensionComboBox.SelectedIndex = -1;
                await new ExtensionLibraryForm().ShowDialog(this);
                RefreshInstalledExtensions();

                if (_lastSelectedGameName != null && extensionComboBox.Items.Contains(_lastSelectedGameName))
                {
                    extensionComboBox.SelectedItem = _lastSelectedGameName;
                }

                UpdateInstallControlsForMode();
                return;
            }

            if (selectedName != null)
            {
                _lastSelectedGameName = selectedName;
            }

            UpdateInstallControlsForMode();
        }

        private async void installBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (modsTreeView.Items.Count == 0)
            {
                await CUiUtils.ShowMessageAsync(this, "Please add at least one mod to the list to begin patching.");
                return;
            }

            var selectedId = _catalog.GetId(extensionComboBox.SelectedItem as string);
            var selectedExtension = _catalog.Get(extensionComboBox.SelectedItem as string);
            if (selectedId == null || selectedExtension == null)
            {
                await CUiUtils.ShowMessageAsync(this, "Please select a target game.");
                return;
            }

            IModInstallTarget target;
            if (IsRemoteMode)
            {
                if (_ftpConnectionInfo == null)
                {
                    var connectionForm = new FtpConnectionForm(selectedExtension.TitleId, _ftpConnectionInfo);
                    if (await connectionForm.ShowDialog<bool>(this) != true || connectionForm.ConnectionInfo == null)
                    {
                        return;
                    }
                    _ftpConnectionInfo = connectionForm.ConnectionInfo;
                }

                var remoteRoot = CRemotePath.GetModded3dsRomfsRoot(selectedExtension.TitleId);
                target = new CFtpInstallTarget(_ftpTransport, _ftpConnectionInfo.Value, remoteRoot);
            }
            else
            {
                var localDir = _installDirectories.Get(selectedId);
                if (string.IsNullOrWhiteSpace(localDir))
                {
                    await CUiUtils.ShowMessageAsync(this, "Please select a mod installation directory.");
                    return;
                }

                if (!localDir.Contains(selectedExtension.TitleId, StringComparison.OrdinalIgnoreCase))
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

            var faToLoad = Path.Combine(CGeneralUtils.ExtensionInstallDirectory, selectedId, "patchable.fa");
            var mods = _modList.GetModsLeastToMostImportant();

            SetInstallingState(true);
            try
            {
                var status = new Progress<string>(message => installBtn.Content = message);
                var percent = new Progress<int>(percentage => installBtn.Content = $"Uploading... {percentage}%");
                await _installer.InstallAsync(faToLoad, selectedExtension.FAName, mods, target, status, percent);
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

            var id = _catalog.GetId(extensionComboBox.SelectedItem as string);
            if (id == null) return;
            _installDirectories.Set(id, modInstallPathTextBox.Text ?? string.Empty);
        }

        private async void addByFolderItem_Click(object? sender, RoutedEventArgs e)
        {
            var selectedPath = await CUiUtils.ChooseFolderAsync(this, "Select the mod folder you want to add");
            if (selectedPath == null)
            {
                return;
            }

            try
            {
                var exeFsMode = await ResolveExeFsModeAsync(selectedPath);
                if (exeFsMode == null)
                {
                    return;
                }

                var project = CYwmlProjectReader.Read(selectedPath);
                AddModToTree(project, selectedPath, exeFsMode.Value);
            }
            catch (FileNotFoundException)
            {
                await CUiUtils.ShowMessageAsync(this, "Invalid YWML project: make sure you have a project configuration file (ywml.json)");
            }
            catch (InvalidDataException ex)
            {
                await CUiUtils.ShowMessageAsync(this, WRONG_STRUCT_MSG + ex.Message);
            }
        }

        private async void addByArchiveItem_Click(object? sender, RoutedEventArgs e)
        {
            var archivePath = await CUiUtils.ChooseArchiveFileAsync(this, "Select the mod archive you want to add");
            if (archivePath == null)
            {
                return;
            }

            var loadingForm = new ArchiveLoadingForm(Path.GetFileName(archivePath));
            loadingForm.Show(this);
            IsEnabled = false;

            try
            {
                var progress = new Progress<int>(loadingForm.SetProgress);
                var imported = await Task.Run(() => _archiveImporter.Import(archivePath, progress));
                loadingForm.Close();
                IsEnabled = true;

                var archiveExeFsMode = await ResolveExeFsModeAsync(imported.ProjectPath);
                if (archiveExeFsMode == null)
                {
                    return;
                }
                AddModToTree(imported.Project, imported.ProjectPath, archiveExeFsMode.Value);
            }
            catch (NotSupportedException ex)
            {
                loadingForm.Close();
                IsEnabled = true;
                await CUiUtils.ShowMessageAsync(this, ex.Message);
            }
            catch (FileNotFoundException)
            {
                loadingForm.Close();
                IsEnabled = true;
                await CUiUtils.ShowMessageAsync(this, WRONG_STRUCT_MSG + "ywml.json was not found after extraction");
            }
            catch (InvalidDataException ex)
            {
                loadingForm.Close();
                IsEnabled = true;
                await CUiUtils.ShowMessageAsync(this, $"Invalid YWML project archive:\n\n{ex.Message}");
            }
            catch (Exception ex)
            {
                loadingForm.Close();
                IsEnabled = true;
                await CUiUtils.ShowMessageAsync(this, $"Could not read the archive:\n\n{ex.Message}");
            }
            finally
            {
                IsEnabled = true;
                loadingForm.Close();
            }
        }

        private async Task<SExeFsMode?> ResolveExeFsModeAsync(string modPath)
        {
            var warning = CWarningService.CheckExeFs(modPath);
            if (warning == null)
            {
                return SExeFsMode.ValidOnly;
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
            var selectedExt = _catalog.Get(extensionComboBox.SelectedItem as string);
            if (selectedExt == null)
            {
                await CUiUtils.ShowMessageAsync(this, "You must select a target game to generate an installation dir");
                return;
            }

            var f = new AutoInstallDirForm(selectedExt);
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
    }
}
