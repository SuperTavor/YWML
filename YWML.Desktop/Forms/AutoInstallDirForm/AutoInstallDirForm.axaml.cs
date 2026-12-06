using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.ExtensionLibrary.DataClasses;
using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Forms
{
    public partial class AutoInstallDirForm : Window
    {
        private static readonly IReadOnlyDictionary<SPlatform, (string Folder, string? FlatpakId)> _linuxEmulators =
            new Dictionary<SPlatform, (string Folder, string? FlatpakId)>
            {
                [SPlatform.Citra] = ("citra-emu", "org.citra_emu.citra"),
                [SPlatform.Azahar] = ("azahar-emu", "org.azahar_emu.Azahar"),
                [SPlatform.AzaharPlus] = ("azaharplus-emu", null),
                [SPlatform.Mandarine] = ("mandarine-emu", null),
            };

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
            if (platComboBox.SelectedItem is not SPlatform selectedPlatform)
            {
                return;
            }

            if (selectedPlatform != SPlatform.Modded3DS)
            {
                modInstallDir = GetEmulatorModDir(selectedPlatform, _selectedExt.TitleId);
            }
            else
            {
                await CUiUtils.ShowMessageAsync(this, "Your 3DS microSD card must be inserted into your computer. Please insert it if you haven't already before proceeding.\n\nClick 'OK' to select your 3DS microSD card's drive or folder when prompted to in the file explorer. (On Windows it typically shows up as a drive letter such as D:/ — open \"This PC\" and select it. On macOS or Linux, select the mounted microSD volume or folder.)");
                var selFolder = await CUiUtils.ChooseFolderAsync(this, "Please choose your 3DS microSD card's drive");
                if (selFolder != null)
                {
                    selFolder = Path.TrimEndingDirectorySeparator(selFolder);
                    modInstallDir = Path.Combine(selFolder, "luma", "titles", _selectedExt.TitleId);
                }
                else
                {
                    await CUiUtils.ShowMessageAsync(this, "Operation was cancelled.");
                    return;
                }
            }
            GeneratedInstallPath = Path.Combine(modInstallDir, "romfs");
            this.Close();
        }

        private static string GetEmulatorModDir(SPlatform selectedPlatform, string titleId)
        {
            var platformName = selectedPlatform.ToString();

            if (OperatingSystem.IsWindows())
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    platformName, "load", "mods", titleId);
            }

            var homeDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (OperatingSystem.IsMacOS())
            {
                return Path.Combine(
                    homeDir, "Library", "Application Support", platformName, "load", "mods", titleId);
            }

            var emulatorFolder = platformName;

            if (_linuxEmulators.TryGetValue(selectedPlatform, out var linuxEmu))
            {
                emulatorFolder = linuxEmu.Folder;

                if (linuxEmu.FlatpakId != null)
                {
                    var flatpakDataDir = Path.Combine(homeDir, ".var", "app", linuxEmu.FlatpakId, "data", linuxEmu.Folder);

                    if (Directory.Exists(flatpakDataDir))
                    {
                        return Path.Combine(flatpakDataDir, "load", "mods", titleId);
                    }
                }
            }

            var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            var dataDir = string.IsNullOrWhiteSpace(xdgDataHome)
                ? Path.Combine(homeDir, ".local", "share")
                : xdgDataHome;

            return Path.Combine(dataDir, emulatorFolder, "load", "mods", titleId);
        }
    }
}
