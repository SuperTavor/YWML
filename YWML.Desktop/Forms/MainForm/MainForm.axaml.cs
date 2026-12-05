using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.Forms;
using YWML.Src.Forms.LoadForm;
using YWML.Src.Updates;
using YWML.Src.Utils.GeneralUtils;

namespace YWML
{
    public partial class MainForm : Window
    {
        private readonly CUpdateFlow _updateFlow;
        private bool _updateChecked;
        private bool _modalOpen;

        public MainForm()
        {
            InitializeComponent();
            verLabel.Text = CGeneralUtils.APP_VERSION;

            _updateFlow = new CUpdateFlow(new CDesktopUpdatePlatform(this));
            Opened += MainForm_Shown;
            Activated += MainForm_Activated;
        }

        private async void MainForm_Shown(object? sender, EventArgs e)
        {
            if (_updateChecked)
            {
                return;
            }

            _updateChecked = true;
            await _updateFlow.CheckAsync();
            await PresentUpdateIfIdleAsync();
        }

        private async void MainForm_Activated(object? sender, EventArgs e)
        {
            await PresentUpdateIfIdleAsync();
        }

        private async Task PresentUpdateIfIdleAsync()
        {
            if (_modalOpen || !IsEnabled || !_updateFlow.HasPending)
            {
                return;
            }

            await _updateFlow.PresentPendingAsync();
        }

        private async void extLibBtn_Click(object? sender, RoutedEventArgs e)
        {
            try
            {
                _modalOpen = true;
                await new ExtensionLibraryForm().ShowDialog(this);
            }
            finally
            {
                _modalOpen = false;
            }
            await PresentUpdateIfIdleAsync();
        }

        private async void button2_Click(object? sender, RoutedEventArgs e)
        {
            try
            {
                _modalOpen = true;
                await new LoadForm().ShowDialog(this);
            }
            finally
            {
                _modalOpen = false;
            }
            await PresentUpdateIfIdleAsync();
        }

        private async void configOpenBtn_Click(object? sender, RoutedEventArgs e)
        {
            var filePath = Path.GetFullPath(CGeneralUtils.WritableConfigPath);
            if (File.Exists(filePath))
            {
                ProcessStartInfo psi;
                if (OperatingSystem.IsWindows())
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"/select,\"{filePath}\"",
                        UseShellExecute = true
                    };
                }
                else if (OperatingSystem.IsMacOS())
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "open",
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add("-R");
                    psi.ArgumentList.Add(filePath);
                }
                else
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "xdg-open",
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add(Path.GetDirectoryName(filePath)!);
                }

                Process.Start(psi);
            }
            else
            {
                await CUiUtils.ShowMessageAsync(this, "Config file is not found.");
            }
        }

        private async void button1_Click(object? sender, RoutedEventArgs e)
        {
            try
            {
                _modalOpen = true;
                var f = new MigrateModForm();
                await f.ShowDialog(this);
            }
            finally
            {
                _modalOpen = false;
            }
            await PresentUpdateIfIdleAsync();
        }
    }
}
