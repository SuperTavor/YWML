using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Forms
{
    public partial class AutoInstallDirForm : Window
    {
        private CInstalledExtensionMetadata _selectedExt = null!;
        public string? GeneratedInstallPath;

        public AutoInstallDirForm()
        {
            InitializeComponent();
        }

        public AutoInstallDirForm(CInstalledExtensionMetadata selectedExt)
            : this()
        {
            _selectedExt = selectedExt;
            platComboBox.ItemsSource = Enum.GetValues(typeof(SPlatform));
            platComboBox.SelectedIndex = 0;
        }

        private async void genModDirBtn_Click(object? sender, RoutedEventArgs e)
        {
            string modInstallDir = string.Empty;
            var selectedPlatform = platComboBox.SelectedItem?.ToString() ?? string.Empty;

            if (selectedPlatform != "Modded3DS")
            {
                modInstallDir = $"C:/Users/{Environment.UserName}/AppData/Roaming/{selectedPlatform}/load/mods/{_selectedExt.TitleId}";
            }
            else
            {
                await CUiUtils.ShowMessageAsync(this, "Your 3DS microSD drive must be inserted into your computer. Please insert it if you haven't already before proceeding.\n\nClick 'OK' to select your 3DS microSD card's drive when prompted to in the file explorer. (For example: When inserting my microSD card, it showed up as the D:/ drive. So I went to \"This PC\", selected my D:/ drive and pressed \"open\". ");
                var selFolder = await CUiUtils.ChooseFolderAsync(this, "Please choose your 3DS microSD card's drive");
                if (selFolder != null)
                {
                    if (selFolder.EndsWith("\\"))
                        selFolder = selFolder.Remove(selFolder.Length - 1);
                    modInstallDir = $"{selFolder}/luma/titles/{_selectedExt.TitleId}";
                }
                else
                {
                    await CUiUtils.ShowMessageAsync(this, "Operation was cancelled.");
                    return;
                }
            }
            GeneratedInstallPath = modInstallDir + "/romfs";
            this.Close();
        }
    }
}
