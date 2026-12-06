using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.ExtensionLibrary;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.Forms
{
    public partial class ExtensionLibraryForm : Window
    {
        private const string InstalledCategory = "Installed";

        private CExtensionLibrary _lib;
        private bool _busy;

        public ExtensionLibraryForm()
        {
            InitializeComponent();
            _lib = new CExtensionLibrary();
            this.Closing += ExtensionLibraryForm_Closing;
            uninstallBtn.IsEnabled = false;
        }

        private async void ExtensionLibraryForm_Load(object? sender, EventArgs e)
        {
            _lib.LoadInstalledList();
            try
            {
                await Task.Run(() => _lib.FetchData());
            }
            catch (HttpRequestException)
            {
                var result = await CUiUtils.ShowConfirmAsync(
                    this,
                    "An error occurred while fetching the latest extension library. Would you like to try using a cached extension library (It may be missing new extension or even straight up including broken links)?",
                    "Error");

                if (!result)
                {
                    this.Close();
                    return;
                }

                if (!File.Exists(CGeneralUtils.ExtensionLibraryCachePath))
                {
                    await CUiUtils.ShowMessageAsync(this, "Sorry, there isn't a previously cached version of the extension library on this device.");
                    this.Close();
                    return;
                }

                await CUiUtils.ShowMessageAsync(this, "Cache available. Loading now");
                try
                {
                    _lib.LoadCachedData();
                }
                catch
                {
                    this.Close();
                    return;
                }
            }

            BuildTree();
        }

        private void BuildTree()
        {
            extensionsTreeView.Items.Clear();

            var installedNode = new TreeViewItem
            {
                Header = InstalledCategory,
                IsExpanded = true,
            };
            foreach (var ext in GetInstalledExtensions())
            {
                installedNode.Items.Add(CreateExtensionNode(ext, showInstalledSuffix: false));
            }
            extensionsTreeView.Items.Add(installedNode);

            var categoryNodes = new Dictionary<string, TreeViewItem>();
            foreach (var cat in _lib.ExtensionInfo.ExtensionCategories)
            {
                var catNode = new TreeViewItem { Header = cat };
                categoryNodes[cat] = catNode;
                extensionsTreeView.Items.Add(catNode);
            }

            foreach (var ext in _lib.ExtensionInfo.ExtensionList)
            {
                var installed = _lib.InstalledList.ContainsKey(ext.Id);
                foreach (var cat in _lib.ExtensionInfo.ExtensionCategories)
                {
                    if (ext.Name.Contains(cat))
                    {
                        categoryNodes[cat].Items.Add(CreateExtensionNode(ext, installed));
                    }
                }
            }

            UpdateButtonStates();
        }

        private List<CExtension> GetInstalledExtensions()
        {
            var library = _lib.ExtensionInfo?.ExtensionList;
            var result = new List<CExtension>();

            foreach (var pair in _lib.InstalledList)
            {
                var ext = library?.Find(e => e.Id == pair.Key);
                if (ext == null)
                {
                    var metadata = pair.Value;
                    ext = new CExtension
                    {
                        Id = pair.Key,
                        Name = metadata.Name,
                        OgFAName = metadata.FAName,
                        TitleId = metadata.TitleId,
                        IsDisableAutoInstall = metadata.IsDisableAutoInstall
                    };
                }

                result.Add(ext);
            }

            return result;
        }

        private static TreeViewItem CreateExtensionNode(CExtension ext, bool showInstalledSuffix)
        {
            var text = ext.FileSize > 0 ? $"{ext.Name} ({ext.FileSize} MiB)" : ext.Name;
            if (showInstalledSuffix)
            {
                text += " (Installed)";
            }

            return new TreeViewItem { Header = text, Tag = ext };
        }

        private async void installBtn_Click(object? sender, RoutedEventArgs e)
        {
            if ((extensionsTreeView.SelectedItem as TreeViewItem)?.Tag is not CExtension toInstall)
            {
                return;
            }

            SetBusy(true);
            try
            {
                statusLabel.Text = "Downloading LZMA extension";
                percentageLabel.Text = string.Empty;
                await toInstall.InstallAsync(
                    new Progress<string>(message => statusLabel.Text = message),
                    new Progress<int>(percentage => percentageLabel.Text = $"{percentage}%"),
                    _lib.InstalledList);
            }
            catch (Exception ex)
            {
                await CUiUtils.ShowMessageAsync(this, $"Could not install the extension.\n\n{ex.Message}", "YWML");
                return;
            }
            finally
            {
                SetBusy(false);
            }

            BuildTree();
        }

        private async void uninstallBtn_Click(object? sender, RoutedEventArgs e)
        {
            if ((extensionsTreeView.SelectedItem as TreeViewItem)?.Tag is not CExtension toUninstall)
            {
                return;
            }

            percentageLabel.Text = string.Empty;
            SetBusy(true);
            try
            {
                await toUninstall.UninstallAsync(_lib.InstalledList);
            }
            catch (Exception ex)
            {
                await CUiUtils.ShowMessageAsync(this, $"Could not uninstall the extension.\n\n{ex.Message}", "YWML");
                return;
            }
            finally
            {
                SetBusy(false);
            }

            BuildTree();
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            UpdateButtonStates();
        }

        private void extensionsTreeView_AfterSelect(object? sender, SelectionChangedEventArgs e)
        {
            UpdateButtonStates(extensionsTreeView.SelectedItem as TreeViewItem);
        }

        private void UpdateButtonStates(TreeViewItem? node = null)
        {
            if (_busy)
            {
                exitBtn.IsEnabled = false;
                installBtn.IsEnabled = false;
                uninstallBtn.IsEnabled = false;
                return;
            }

            exitBtn.IsEnabled = true;
            installBtn.IsEnabled = false;
            uninstallBtn.IsEnabled = false;

            node ??= extensionsTreeView.SelectedItem as TreeViewItem;

            if (node?.Tag is not CExtension ext)
            {
                return;
            }

            if (_lib.InstalledList.ContainsKey(ext.Id))
            {
                uninstallBtn.IsEnabled = true;
            }
            else
            {
                installBtn.IsEnabled = true;
            }
        }

        public void ExtensionLibraryForm_Closing(object? sender, WindowClosingEventArgs e)
        {
            _lib.SaveInstalledList();
        }

        private void exitBtn_Click(object? sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
