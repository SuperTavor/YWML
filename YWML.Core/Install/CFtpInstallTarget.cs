using YWML.Src.RemoteInstall;
using YWML.Src.RemoteInstall.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.Install
{
    public class CFtpInstallTarget : IModInstallTarget
    {
        private const string ROMFS_STAGING_FOLDER = "romfs";

        private readonly IFtpTransport _transport;
        private readonly SFtpConnectionInfo _connectionInfo;
        private readonly string _remoteRoot;
        private readonly string _stagingRoot;

        public CFtpInstallTarget(IFtpTransport transport, SFtpConnectionInfo connectionInfo, string remoteRoot, string? stagingRoot = null)
        {
            _transport = transport;
            _connectionInfo = connectionInfo;
            _remoteRoot = remoteRoot;
            _stagingRoot = stagingRoot ?? CGeneralUtils.RemoteInstallStagingDir;
        }

        public async Task InstallAsync(
            Action<Stream> writeFa,
            string faName,
            Dictionary<string, string> rawFiles,
            Dictionary<string, string> exeFsFiles,
            IProgress<string> status,
            IProgress<int> percent,
            CancellationToken cancellationToken = default)
        {
            DeleteStaging();

            try
            {
                status.Report("Preparing files...");

                var romFsStaging = Path.Combine(_stagingRoot, ROMFS_STAGING_FOLDER);
                var faStagingPath = Path.Combine(romFsStaging, faName);
                await Task.Run(() =>
                {
                    using var faStream = new FileSystemInstallDestination(romFsStaging).OpenWrite(faName);
                    writeFa(faStream);
                }, cancellationToken);

                status.Report("Connecting...");
                await _transport.ConnectAsync(_connectionInfo, cancellationToken);

                var remoteParentRoot = CRemotePath.GetDirectoryName(_remoteRoot) ?? _remoteRoot;
                var ensuredDirs = new HashSet<string>(StringComparer.Ordinal) { remoteParentRoot };
                await _transport.EnsureDirectoryAsync(remoteParentRoot, cancellationToken);

                status.Report("Uploading...");
                await UploadFilesAsync(faStagingPath, faName, rawFiles, exeFsFiles, remoteParentRoot, ensuredDirs, percent, cancellationToken);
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

        private async Task UploadFilesAsync(
            string faStagingPath,
            string faName,
            Dictionary<string, string> rawFiles,
            Dictionary<string, string> exeFsFiles,
            string remoteParentRoot,
            HashSet<string> ensuredDirs,
            IProgress<int> percent,
            CancellationToken cancellationToken)
        {
            var uploads = new List<(string LocalPath, string RemotePath, long Size)>(1 + rawFiles.Count + exeFsFiles.Count);
            long totalBytes = 0;

            void AddUpload(string localPath, string remotePath)
            {
                long size = new FileInfo(localPath).Length;
                uploads.Add((localPath, remotePath, size));
                totalBytes += size;
            }

            AddUpload(faStagingPath, CRemotePath.Combine(_remoteRoot, faName));
            foreach (var rawFile in rawFiles)
                AddUpload(rawFile.Key, CRemotePath.Combine(_remoteRoot, Path.GetRelativePath(rawFile.Value, rawFile.Key)));
            foreach (var exeFsFile in exeFsFiles)
                AddUpload(exeFsFile.Value, CRemotePath.Combine(remoteParentRoot, exeFsFile.Key));

            long uploadedBytes = 0;
            foreach (var (localPath, remotePath, fileSize) in uploads)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var remoteDirectory = CRemotePath.GetDirectoryName(remotePath);
                if (!string.IsNullOrEmpty(remoteDirectory) && ensuredDirs.Add(remoteDirectory))
                    await _transport.EnsureDirectoryAsync(remoteDirectory, cancellationToken);

                var baseUploaded = uploadedBytes;
                var currentTotal = totalBytes;
                var fileProgress = new CProgress<int>(p =>
                    percent.Report(currentTotal == 0 ? 100 : (int)((baseUploaded + fileSize * p / 100) * 100 / currentTotal)));

                await _transport.UploadFileAsync(localPath, remotePath, fileProgress, cancellationToken);
                uploadedBytes += fileSize;
            }

            percent.Report(100);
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
