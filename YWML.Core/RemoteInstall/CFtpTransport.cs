using System.Text;
using FluentFTP;
using YWML.Src.RemoteInstall.DataClasses;

namespace YWML.Src.RemoteInstall
{
    public class CFtpTransport : IFtpTransport
    {
        private AsyncFtpClient? _client;
        private readonly HashSet<string> _createdDirectories = new(StringComparer.Ordinal);

        public async Task ConnectAsync(SFtpConnectionInfo info, CancellationToken cancellationToken = default)
        {
            _createdDirectories.Clear();
            _client = new AsyncFtpClient(info.Host, "anonymous", "anonymous", info.Port);
            _client.Encoding = Encoding.Latin1;
            await _client.Connect(cancellationToken);
        }

        public async Task EnsureDirectoryAsync(string remotePath, CancellationToken cancellationToken = default)
        {
            if (_client == null)
            {
                throw new InvalidOperationException("FTP client is not connected.");
            }

            var parts = CRemotePath.ToPosix(remotePath).Split('/', StringSplitOptions.RemoveEmptyEntries);
            var current = "";
            foreach (var part in parts)
            {
                current += "/" + part;
                if (!_createdDirectories.Contains(current))
                {
                    await _client.CreateDirectory(current, cancellationToken);
                    _createdDirectories.Add(current);
                }
            }
        }

        public async Task UploadFileAsync(string localPath, string remotePath, IProgress<int>? percent = null, CancellationToken cancellationToken = default)
        {
            if (_client == null)
            {
                throw new InvalidOperationException("FTP client is not connected.");
            }

            var progress = percent == null ? null : new Progress<FtpProgress>(p => percent.Report((int)p.Progress));
            await _client.UploadFile(localPath, remotePath, FtpRemoteExists.Overwrite, false, FtpVerify.None, progress, cancellationToken);
        }

        public async Task DisconnectAsync()
        {
            _createdDirectories.Clear();
            if (_client != null)
            {
                await _client.Disconnect();
                _client.Dispose();
                _client = null;
            }
        }
    }
}
