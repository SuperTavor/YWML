using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using YWML.Src.ConfigManager;
using YWML.Src.Forms;
using YWML.Src.Loader.Archive;
using YWML.Src.Utils.GeneralUtils;

namespace YWML
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                _ = StartupAsync(desktop);
            }

            base.OnFrameworkInitializationCompleted();
        }

        private async Task StartupAsync(IClassicDesktopStyleApplicationLifetime desktop)
        {
            CGeneralUtils.Initialize(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YWML"));

            try
            {
                CConfigManager.Initialize();
            }
            catch (InvalidDataException ex)
            {
                await CUiUtils.ShowMessageAsync(null, ex.Message);
                desktop.Shutdown();
                return;
            }
            catch (Exception ex)
            {
                await CUiUtils.ShowMessageAsync(null, $"YWML failed to start:\n\n{ex.Message}");
                desktop.Shutdown();
                return;
            }

            if (!Directory.Exists(CGeneralUtils.YWMLDataDir))
            {
                CConfigManager.Cfg.IsUpdateFirstBoot = false;
                CConfigManager.UpdateConfig();
            }

            if (CConfigManager.Cfg.IsUpdateFirstBoot)
            {
                await CUiUtils.ShowMessageAsync(
                    null,
                    "YWML 1.1 introduced a restructure to the extension library, which means it unfortunately has to erase all previously installed extensions from your computer.\nDon't worry, you can reinstall all the extensions from the new and improved extension library!");
                Directory.Delete(CGeneralUtils.YWMLDataDir, true);
                CConfigManager.Cfg.IsUpdateFirstBoot = false;
                CConfigManager.UpdateConfig();
            }

            Directory.CreateDirectory(CGeneralUtils.YWMLDataDir);
            CArchiveModImporter.CleanupRoot(CGeneralUtils.ZipModsStagingDir);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            var mainWindow = new MainForm();
            desktop.MainWindow = mainWindow;
            mainWindow.Show();
        }
    }
}
