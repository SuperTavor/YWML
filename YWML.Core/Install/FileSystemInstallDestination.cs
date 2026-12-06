namespace YWML.Src.Install
{
    public class FileSystemInstallDestination : IInstallDestination
    {
        private const int STREAM_BUFFER_SIZE = 128 * 1024;
        private readonly string _root;

        public FileSystemInstallDestination(string root)
        {
            _root = root;
        }

        public IInstallDestination Parent => new FileSystemInstallDestination(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(_root))!);

        public Stream OpenWrite(string relativePath)
        {
            var path = PreparePath(relativePath);
            return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, STREAM_BUFFER_SIZE);
        }

        internal void WriteFileAtomically(string relativePath, Action<Stream> write)
        {
            var path = PreparePath(relativePath);
            var tempPath = path + ".ywml.tmp";
            try
            {
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, STREAM_BUFFER_SIZE))
                {
                    write(stream);
                }

                File.Move(tempPath, path, overwrite: true);
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
                throw;
            }
        }

        public void DeleteDirectory(string relativePath)
        {
            var path = Path.Combine(_root, relativePath);
            if (!Directory.Exists(path))
            {
                return;
            }

            ClearReadOnly(path);
            Directory.Delete(path, true);
        }

        private static void ClearReadOnly(string path)
        {
            var rootAttributes = File.GetAttributes(path);
            if ((rootAttributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, rootAttributes & ~FileAttributes.ReadOnly);
            }

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                ClearReadOnlyAttribute(file);
            }

            foreach (var directory in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories))
            {
                ClearReadOnlyAttribute(directory);
            }
        }

        private static void ClearReadOnlyAttribute(string path)
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }
        }

        internal void CopyFile(string sourcePath, string relativePath)
        {
            var path = PreparePath(relativePath);
            if (File.Exists(path))
            {
                var attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }
            }

            File.Copy(sourcePath, path, overwrite: true);

            var copiedAttrs = File.GetAttributes(path);
            if ((copiedAttrs & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, copiedAttrs & ~FileAttributes.ReadOnly);
            }
        }

        private string PreparePath(string relativePath)
        {
            var path = Path.Combine(_root, relativePath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            return path;
        }
    }
}
