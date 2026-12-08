using YWML.Src.Loader.DataClasses;
using YWML.Src.Utils.Arc0Ex;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;

namespace YWML.Src.Loader
{
    public static class CLoader
    {
        private const string PROJECT_CONFIG_FILE = "ywml.json";

        public static SModLoadResult ModifyFA(IReadOnlyList<(string Path, SExeFsMode ExeFsMode)> modsLeastToMostImportant, string faToLoad, bool mergeXpck = true)
        {
            var fs = new FileStream(faToLoad, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.SequentialScan);

            try
            {
                var arcEx = new CARC0Ex(fs);

                var filesToPatch = new Dictionary<string, List<string>>();
                var rawFilesByRelative = new Dictionary<string, (string FullPath, string ModRoot)>(StringComparer.OrdinalIgnoreCase);
                var exeFsFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var mod in modsLeastToMostImportant)
                {
                    var modPath = mod.Path;
                    var includePath = FindSubdirectory(modPath, "include");
                    var codePath = FindSubdirectory(modPath, CExeFsFolder.Name);

                    foreach (var file in Directory.EnumerateFiles(modPath, "*", SearchOption.AllDirectories))
                    {
                        if (Path.GetFileName(file).Equals(PROJECT_CONFIG_FILE, StringComparison.OrdinalIgnoreCase)
                            || IsInsideDirectory(file, includePath)
                            || IsInsideDirectory(file, codePath))
                        {
                            continue;
                        }

                        var relativePath = Path.GetRelativePath(modPath, file).Replace('\\', '/');
                        rawFilesByRelative[relativePath] = (file, modPath);
                    }

                    if (Directory.Exists(includePath))
                    {
                        foreach (var file in Directory.EnumerateFiles(includePath, "*", SearchOption.AllDirectories))
                        {
                            var relativePath = Path.GetRelativePath(includePath, file).Replace('\\', '/');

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

                var overlapping = new List<(string RelativePath, List<string> Paths)>();

                foreach (var entry in filesToPatch)
                {
                    if (entry.Value.Count == 1 || !mergeXpck)
                    {
                        var path = entry.Value[^1];
                        arcEx.AddOrReplace(entry.Key, new SubMemoryStream(path, new FileInfo(path).Length));
                    }
                    else
                    {
                        overlapping.Add((entry.Key, entry.Value));
                    }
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
                    RawFiles = rawFilesByRelative.Values.ToDictionary(x => x.FullPath, x => x.ModRoot),
                    ExeFsFiles = exeFsFiles,
                };
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        public static SPluginModLoadResult BuildLoose(IReadOnlyList<(string Path, SExeFsMode ExeFsMode)> modsLeastToMostImportant, bool mergeXpck = true)
        {
            var filesByRelative = new Dictionary<string, (string CanonicalPath, List<string> Paths)>(StringComparer.OrdinalIgnoreCase);
            var ipsFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var exeFsFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int ipsIndex = 0;

            foreach (var mod in modsLeastToMostImportant)
            {
                var modPath = mod.Path;
                var includePath = FindSubdirectory(modPath, "include");
                var codePath = FindSubdirectory(modPath, CExeFsFolder.Name);
                int rawFileCount = 0;

                foreach (var file in Directory.EnumerateFiles(modPath, "*", SearchOption.AllDirectories))
                {
                    if (Path.GetFileName(file).Equals(PROJECT_CONFIG_FILE, StringComparison.OrdinalIgnoreCase)
                        || IsInsideDirectory(file, includePath)
                        || IsInsideDirectory(file, codePath))
                    {
                        continue;
                    }

                    AddRelativeFile(filesByRelative, Path.GetRelativePath(modPath, file).Replace('\\', '/'), file);
                    rawFileCount++;
                }

                if (Directory.Exists(includePath))
                {
                    foreach (var file in Directory.EnumerateFiles(includePath, "*", SearchOption.AllDirectories))
                    {
                        AddRelativeFile(filesByRelative, Path.GetRelativePath(includePath, file).Replace('\\', '/'), file);
                    }
                }

                var codeFiles = CExeFsFolder.CollectFiles(modPath, mod.ExeFsMode);

                foreach (var file in codeFiles.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                {
                    if (file.Key.EndsWith(".ips", StringComparison.OrdinalIgnoreCase))
                    {
                        ipsFiles[$"{ipsIndex:D2}_{file.Key}"] = file.Value;
                        ipsIndex++;
                    }
                    else
                    {
                        exeFsFiles[file.Key] = file.Value;
                    }
                }

                if (!Directory.Exists(includePath) && rawFileCount == 0 && codeFiles.Count == 0)
                {
                    throw new DirectoryNotFoundException("Make sure you have an include folder.");
                }
            }

            var looseFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var mergedFiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var overlapping = new List<(string RelativePath, List<string> Paths)>();

            foreach (var entry in filesByRelative.Values)
            {
                if (entry.Paths.Count == 1 || !mergeXpck)
                {
                    looseFiles[entry.CanonicalPath] = entry.Paths[^1];
                }
                else
                {
                    overlapping.Add((entry.CanonicalPath, entry.Paths));
                }
            }

            if (overlapping.Count == 1)
            {
                mergedFiles[overlapping[0].RelativePath] = CXpckMerger.MergeFiles(overlapping[0].Paths);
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
                    mergedFiles[overlapping[i].RelativePath] = mergedPayloads[i];
                }
            }

            return new SPluginModLoadResult
            {
                LooseFiles = looseFiles,
                MergedFiles = mergedFiles,
                IpsFiles = ipsFiles,
                ExeFsFiles = exeFsFiles,
            };
        }

        private static void AddRelativeFile(Dictionary<string, (string CanonicalPath, List<string> Paths)> filesByRelative, string relativePath, string file)
        {
            if (filesByRelative.TryGetValue(relativePath, out var entry))
            {
                entry.Paths.Add(file);
                filesByRelative[relativePath] = (relativePath, entry.Paths);
                return;
            }

            filesByRelative[relativePath] = (relativePath, new List<string> { file });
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
