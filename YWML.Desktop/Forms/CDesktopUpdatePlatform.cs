using System.Diagnostics;
using System.Net.NetworkInformation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using YWML.Src.Updates;
using YWML.Src.Updates.DataClasses;

namespace YWML.Src.Forms
{
    public sealed class CDesktopUpdatePlatform : IUpdatePlatform
    {
        private readonly Window _owner;
        private ArchiveLoadingForm? _progressForm;

        public CDesktopUpdatePlatform(Window owner)
        {
            _owner = owner;
        }

        public SUpdatePlatform Platform => OperatingSystem.IsWindows() ? SUpdatePlatform.Windows : OperatingSystem.IsMacOS() ? SUpdatePlatform.MacOS : SUpdatePlatform.Linux;

        public bool IsConnected => NetworkInterface.GetIsNetworkAvailable();

        public Task<SUpdateChoice> AskAsync(SUpdateInfo update)
        {
            return UpdatePromptForm.PromptAsync(_owner, update);
        }

        public string GetDownloadPath(string assetName)
        {
            return Path.Combine(Path.GetTempPath(), "ywml_update", assetName);
        }

        public IProgress<int>? BeginDownload(SUpdateInfo update)
        {
            _progressForm = new ArchiveLoadingForm(update.AssetName);
            _progressForm.Show(_owner);
            return new Progress<int>(_progressForm.SetProgress);
        }

        public void EndDownload()
        {
            _progressForm?.Close();
            _progressForm = null;
        }

        public void ReportError(string message)
        {
            _ = CUiUtils.ShowMessageAsync(_owner, message, "YWML");
        }

        public Task InstallAsync(SUpdateInfo update, string downloadedFile)
        {
            if (OperatingSystem.IsWindows())
            {
                var process = Process.Start(new ProcessStartInfo(downloadedFile) { UseShellExecute = true });
                if (process == null || process.HasExited)
                {
                    ReportError("The update installer could not be started.");
                }

                return Task.CompletedTask;
            }

            if (OperatingSystem.IsMacOS())
            {
                var psi = new ProcessStartInfo("open") { UseShellExecute = false };
                psi.ArgumentList.Add(downloadedFile);
                var process = Process.Start(psi);
                if (process == null)
                {
                    ReportError("The update installer could not be started.");
                }

                return Task.CompletedTask;
            }

            if (OperatingSystem.IsLinux())
            {
                try
                {
                    File.SetUnixFileMode(downloadedFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

                    var appImagePath = Environment.GetEnvironmentVariable("APPIMAGE");
                    var appImageDirectory = string.IsNullOrEmpty(appImagePath) ? null : Path.GetDirectoryName(appImagePath);

                    if (!string.IsNullOrEmpty(appImagePath) && appImageDirectory != null && Directory.Exists(appImageDirectory))
                    {
                        var stagedPath = appImagePath + ".new";
                        File.Copy(downloadedFile, stagedPath, overwrite: true);
                        File.SetUnixFileMode(stagedPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                        File.Move(stagedPath, appImagePath, overwrite: true);
                        File.Delete(downloadedFile);

                        var process = Process.Start(new ProcessStartInfo(appImagePath) { UseShellExecute = false });
                        if (process == null)
                        {
                            ReportError("The update installer could not be started.");
                        }
                        else
                        {
                            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
                        }
                    }
                    else
                    {
                        var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
                        psi.ArgumentList.Add(Path.GetDirectoryName(downloadedFile)!);
                        var process = Process.Start(psi);
                        if (process == null)
                        {
                            ReportError("The update installer could not be started.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    ReportError($"The update could not be installed:\n\n{ex.Message}");
                }
            }

            return Task.CompletedTask;
        }
    }
}
