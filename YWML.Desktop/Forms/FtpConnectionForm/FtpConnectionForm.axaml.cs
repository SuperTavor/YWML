using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.ConfigManager;
using YWML.Src.RemoteInstall;
using YWML.Src.RemoteInstall.DataClasses;

namespace YWML.Src.Forms
{
    public partial class FtpConnectionForm : Window
    {
        private readonly string _titleId = string.Empty;
        private readonly bool _isPluginMode;

        public SFtpConnectionInfo? ConnectionInfo { get; private set; }
        public string? RemoteRoot { get; private set; }

        public FtpConnectionForm()
        {
            InitializeComponent();
        }

        public FtpConnectionForm(string titleId, SFtpConnectionInfo? existingConnection = null, bool isPluginMode = false)
            : this()
        {
            _titleId = titleId;
            _isPluginMode = isPluginMode;

            RemoteRoot = _isPluginMode ? CRemotePath.GetModded3dsPluginRomfsRoot(titleId) : CRemotePath.GetModded3dsRomfsRoot(titleId);
            infoLabel.Text = $"Upload the mod directly to a modded 3DS running an FTP server (ftpd).\r\nTarget: {RemoteRoot}";

            var prefilled = existingConnection ?? GetSavedConnectionInfo();
            hostTextBox.Text = prefilled.Host;
            portNumeric.Value = CConfigManager.NormalizeFtpPort(prefilled.Port);
        }

        private static SFtpConnectionInfo GetSavedConnectionInfo()
        {
            return new SFtpConnectionInfo
            {
                Host = CConfigManager.Cfg.FtpHost ?? string.Empty,
                Port = CConfigManager.NormalizeFtpPort(CConfigManager.Cfg.FtpPort),
            };
        }

        private SFtpConnectionInfo BuildConnectionInfo()
        {
            return new SFtpConnectionInfo
            {
                Host = (hostTextBox.Text ?? string.Empty).Trim(),
                Port = (int)(portNumeric.Value ?? CConfigManager.NormalizeFtpPort(0)),
            };
        }

        private async Task<bool> ValidateInputAsync()
        {
            if (string.IsNullOrWhiteSpace(hostTextBox.Text))
            {
                await CUiUtils.ShowMessageAsync(this, "Please enter the FTP server address (your 3DS's IP).");
                return false;
            }
            return true;
        }

        private async void testBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (!await ValidateInputAsync())
            {
                return;
            }

            testBtn.IsEnabled = false;
            useBtn.IsEnabled = false;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var transport = new CFtpTransport();
                await transport.ConnectAsync(BuildConnectionInfo(), cts.Token);
                await transport.DisconnectAsync();
                await CUiUtils.ShowMessageAsync(this, "Connection successful! You can now use remote install.");
            }
            catch (Exception ex)
            {
                await CUiUtils.ShowMessageAsync(this, $"Could not connect to the FTP server.\n\n{ex.Message}");
            }
            finally
            {
                testBtn.IsEnabled = true;
                useBtn.IsEnabled = true;
            }
        }

        private async void useBtn_Click(object? sender, RoutedEventArgs e)
        {
            if (!await ValidateInputAsync())
            {
                return;
            }

            var connection = BuildConnectionInfo();

            if (saveInfoCheckBox.IsChecked == true)
            {
                CConfigManager.Cfg.FtpHost = connection.Host;
                CConfigManager.Cfg.FtpPort = connection.Port;
                CConfigManager.UpdateConfig();
            }

            ConnectionInfo = connection;
            RemoteRoot = _isPluginMode ? CRemotePath.GetModded3dsPluginRomfsRoot(_titleId) : CRemotePath.GetModded3dsRomfsRoot(_titleId);
            Close(true);
        }
    }
}
