using YWML.Src.Loader.DataClasses;
using YWML.Src.RemoteInstall;
using YWML.Src.RemoteInstall.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.Install
{
    public class CFtpPluginInstallTarget : IPluginModInstallTarget
    {
        private readonly IFtpTransport _transport;
        private readonly SFtpConnectionInfo _connectionInfo;
        private readonly string _stagingRoot;

        public CFtpPluginInstallTarget(IFtpTransport transport, SFtpConnectionInfo connectionInfo, string? stagingRoot = null)
        {
            _transport = transport;
            _connectionInfo = connectionInfo;
            _stagingRoot = stagingRoot ?? CGeneralUtils.RemoteInstallStagingDir;
        }

        public async Task InstallPluginAsync(
            string titleId,
            string pluginPath,
            SPluginModLoadResult modResult,
            IProgress<string> status,
            IProgress<int> percent,
            CancellationToken cancellationToken = default)
        {
            DeleteStaging();

            try
            {
                if (modResult.MergedFiles.Count > 0)
                {
                    await Task.Run(() =>
                    {
                        var stagingDestination = new FileSystemInstallDestination(_stagingRoot);
                        foreach (var mergedFile in modResult.MergedFiles)
                        {
                            using var stream = stagingDestination.OpenWrite(mergedFile.Key);
                            stream.Write(mergedFile.Value, 0, mergedFile.Value.Length);
                        }
                    }, cancellationToken);
                }

                status.Report("Connecting...");
                await _transport.ConnectAsync(_connectionInfo, cancellationToken);

                var remoteRomfsRoot = CRemotePath.GetModded3dsPluginRomfsRoot(titleId);
                var remoteIpsRoot = CRemotePath.GetModded3dsPluginIpsRoot(titleId);
                var remotePluginPath = CRemotePath.GetModded3dsPluginPath(titleId);
                var remoteTitleRoot = CRemotePath.GetModded3dsTitleRoot(titleId);

                status.Report("Cleaning old mod files...");
                await _transport.DeleteDirectoryAsync(remoteRomfsRoot, cancellationToken);
                await _transport.DeleteDirectoryAsync(remoteIpsRoot, cancellationToken);

                var uploads = new List<(string LocalPath, string RemotePath, long Size)>();
                long totalBytes = 0;

                void AddUpload(string localPath, string remotePath)
                {
                    long size = new FileInfo(localPath).Length;
                    uploads.Add((localPath, remotePath, size));
                    totalBytes += size;
                }

                AddUpload(pluginPath, remotePluginPath);
                foreach (var looseFile in modResult.LooseFiles)
                {
                    AddUpload(looseFile.Value, CRemotePath.Combine(remoteRomfsRoot, looseFile.Key));
                }

                foreach (var mergedFile in modResult.MergedFiles)
                {
                    AddUpload(Path.Combine(_stagingRoot, mergedFile.Key), CRemotePath.Combine(remoteRomfsRoot, mergedFile.Key));
                }

                foreach (var ipsFile in modResult.IpsFiles)
                {
                    AddUpload(ipsFile.Value, CRemotePath.Combine(remoteIpsRoot, ipsFile.Key));
                }

                foreach (var exeFsFile in modResult.ExeFsFiles)
                {
                    AddUpload(exeFsFile.Value, CRemotePath.Combine(remoteTitleRoot, exeFsFile.Key));
                }

                status.Report("Uploading...");
                var ensuredDirs = new HashSet<string>(StringComparer.Ordinal);
                long uploadedBytes = 0;

                foreach (var (localPath, remotePath, fileSize) in uploads)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var remoteDirectory = CRemotePath.GetDirectoryName(remotePath);
                    if (!string.IsNullOrEmpty(remoteDirectory) && ensuredDirs.Add(remoteDirectory))
                    {
                        await _transport.EnsureDirectoryAsync(remoteDirectory, cancellationToken);
                    }

                    var baseUploaded = uploadedBytes;
                    var currentTotal = totalBytes;
                    var fileProgress = new CProgress<int>(p =>
                        percent.Report(currentTotal == 0 ? 100 : (int)((baseUploaded + fileSize * p / 100) * 100 / currentTotal)));

                    await _transport.UploadFileAsync(localPath, remotePath, fileProgress, cancellationToken);
                    uploadedBytes += fileSize;
                }

                percent.Report(100);
            }
            finally
            {
                try
                {
                    await _transport.DisconnectAsync();
                }
                catch
                {

                }

                DeleteStaging();
            }
        }

        private void DeleteStaging()
        {
            if (Directory.Exists(_stagingRoot))
            {
                Directory.Delete(_stagingRoot, true);
            }
        }
    }
}
