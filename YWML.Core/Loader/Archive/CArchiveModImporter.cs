using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Loader.Archive
{
    public class CArchiveModImporter
    {
        private readonly string _stagingRoot;
        private readonly List<string> _stagingDirs = new();

        public CArchiveModImporter(string stagingRoot)
        {
            _stagingRoot = stagingRoot;
        }

        public (string ProjectPath, CYwmlProject Project) Import(string archivePath, IProgress<int>? progress = null)
        {
            var stagingDir = Path.Combine(_stagingRoot, Guid.NewGuid().ToString("N"));

            CYwmlProject project;
            try
            {
                using (var archive = new CYwmlProjectArchive(CArchiveReaderFactory.Open(archivePath)))
                {
                    archive.ExtractTo(stagingDir, progress);
                }

                project = CYwmlProjectReader.Read(stagingDir);
            }
            catch
            {
                TryDeleteDirectory(stagingDir);
                throw;
            }

            _stagingDirs.Add(stagingDir);
            return (stagingDir, project);
        }

        public void Remove(string projectPath)
        {
            var target = Normalize(projectPath);
            if (target == null)
            {
                return;
            }

            for (var index = 0; index < _stagingDirs.Count; index++)
            {
                var stagingDir = _stagingDirs[index];
                var normalized = Normalize(stagingDir);
                if (normalized != null && string.Equals(normalized, target, StringComparison.OrdinalIgnoreCase))
                {
                    _stagingDirs.RemoveAt(index);
                    TryDeleteDirectory(stagingDir);
                    return;
                }
            }
        }

        public void Cleanup()
        {
            foreach (var stagingDir in _stagingDirs)
            {
                TryDeleteDirectory(stagingDir);
            }

            _stagingDirs.Clear();
        }

        public static void CleanupRoot(string stagingRoot)
        {
            TryDeleteDirectory(stagingRoot);
        }

        private static string? Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            try
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            }
            catch
            {
                return null;
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                return;
            }

            try
            {
                ClearReadOnly(path);
                Directory.Delete(path, true);
            }
            catch
            {

            }
        }

        private static void ClearReadOnly(string path)
        {
            ClearReadOnlyAttribute(path);

            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
                {
                    ClearReadOnlyAttribute(entry);
                }
            }
            catch
            {

            }
        }

        private static void ClearReadOnlyAttribute(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                }
            }
            catch
            {

            }
        }
    }
}
