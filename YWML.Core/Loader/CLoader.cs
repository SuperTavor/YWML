using YWML.Src.Loader.DataClasses;
using YWML.Src.Utils.Arc0Ex;
namespace YWML.Src.Loader
{
    public static class CLoader
    {
        private const string PROJECT_CONFIG_FILE = "ywml.json";

        public static SModLoadResult ModifyFA(IReadOnlyList<(string Path, SExeFsMode ExeFsMode)> modsLeastToMostImportant, string faToLoad)
        {
            var fs = new FileStream(faToLoad, FileMode.Open, FileAccess.ReadWrite);

            try
            {
                var arcEx = new CARC0Ex(fs);

                var filesToPatch = new Dictionary<string, List<string>>();
                var rawFiles = new Dictionary<string, string>();
                var exeFsFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var mod in modsLeastToMostImportant)
                {
                    var modPath = mod.Path;
                    var includePath = FindSubdirectory(modPath, "include");
                    var codePath = FindSubdirectory(modPath, CExeFsFolder.Name);

                    foreach (var f in Directory.EnumerateFiles(modPath, "*", SearchOption.AllDirectories)
                                    .Where(file => !IsInsideDirectory(file, includePath) && !IsInsideDirectory(file, codePath)))
                    {
                        rawFiles[f] = modPath;
                    }

                    if (Directory.Exists(includePath))
                    {
                        foreach (var file in Directory.EnumerateFiles(includePath, "*", SearchOption.AllDirectories))
                        {
                            var relativePath = Path.GetRelativePath(includePath, file).Replace("\\", "/");

                            if (!filesToPatch.TryGetValue(relativePath, out var paths))
                            {
                                paths = new List<string>();
                                filesToPatch[relativePath] = paths;
                            }

                            paths.Add(file);
                        }
                    }
                    else
                    {
                        throw new DirectoryNotFoundException("Make sure you have an include folder.");
                    }

                    foreach (var file in CExeFsFolder.CollectFiles(modPath, mod.ExeFsMode))
                    {
                        exeFsFiles[file.Key] = file.Value;
                    }
                }

                var singleModFiles = new List<KeyValuePair<string, List<string>>>();
                var overlapping = new List<(string RelativePath, List<string> Paths)>();

                foreach (var entry in filesToPatch)
                {
                    if (entry.Value.Count == 1)
                    {
                        singleModFiles.Add(entry);
                    }
                    else
                    {
                        overlapping.Add((entry.Key, entry.Value));
                    }
                }

                foreach (var entry in singleModFiles)
                {
                    arcEx.AddOrReplace(entry.Key, File.ReadAllBytes(entry.Value[0]));
                }

                if (overlapping.Count == 1)
                {
                    arcEx.AddOrReplace(overlapping[0].RelativePath, CXpckMerger.MergeFiles(overlapping[0].Paths));
                }
                else if (overlapping.Count > 1)
                {
                    var mergedPayloads = new byte[overlapping.Count][];

                    Parallel.For(0, overlapping.Count, i =>
                    {
                        mergedPayloads[i] = CXpckMerger.MergeFiles(overlapping[i].Paths);
                    });

                    for (int i = 0; i < overlapping.Count; i++)
                    {
                        arcEx.AddOrReplace(overlapping[i].RelativePath, mergedPayloads[i]);
                    }
                }

                return new SModLoadResult
                {
                    Archive = arcEx,
                    RawFiles = rawFiles
                        .Where(x => !Path.GetFileName(x.Key).Equals(PROJECT_CONFIG_FILE, StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(x => x.Key, x => x.Value),
                    ExeFsFiles = exeFsFiles,
                };
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        private static bool IsInsideDirectory(string file, string directory)
        {
            var relative = Path.GetRelativePath(directory, file);
            return !relative.StartsWith("..") && !Path.IsPathRooted(relative);
        }

        private static string FindSubdirectory(string root, string name)
        {
            if (Directory.Exists(root))
            {
                foreach (var directory in Directory.GetDirectories(root))
                {
                    if (Path.GetFileName(directory).Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        return directory;
                    }
                }
            }

            return Path.Combine(root, name);
        }

    }
}
