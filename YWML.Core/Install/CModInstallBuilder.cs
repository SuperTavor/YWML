using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Install
{
    public static class CModInstallBuilder
    {
        public static void Build(IInstallDestination destination, Action<Stream> writeFa, string faName, Dictionary<string, string> rawFiles, Dictionary<string, string> exeFsFiles)
        {
            if (destination is FileSystemInstallDestination fsDestination)
            {
                fsDestination.WriteFileAtomically(faName, writeFa);
            }
            else
            {
                using var faStream = destination.OpenWrite(faName);
                writeFa(faStream);
            }

            foreach (var rawFile in rawFiles)
            {
                CopyFile(rawFile.Key, destination, Path.GetRelativePath(rawFile.Value, rawFile.Key));
            }

            if (exeFsFiles.Count > 0)
            {
                var parent = destination.Parent;
                foreach (var exeFsFile in exeFsFiles)
                {
                    CopyFile(exeFsFile.Value, parent, exeFsFile.Key);
                }
            }
        }

        public static void BuildPlugin(IInstallDestination sdRootDestination, string titleId, string pluginPath, SPluginModLoadResult modResult, IInstallDestination? exeFsDestination = null)
        {
            var romfsRoot = $"mods/{titleId}/romfs";
            var ipsRoot = $"mods/{titleId}/ips";
            var pluginRelativePath = $"luma/plugins/{titleId}/plugin.3gx";

            sdRootDestination.DeleteDirectory(romfsRoot);
            sdRootDestination.DeleteDirectory(ipsRoot);
            CopyFile(pluginPath, sdRootDestination, pluginRelativePath);

            foreach (var looseFile in modResult.LooseFiles)
            {
                CopyFile(looseFile.Value, sdRootDestination, CombineRelative(romfsRoot, looseFile.Key));
            }

            foreach (var mergedFile in modResult.MergedFiles)
            {
                using var stream = sdRootDestination.OpenWrite(CombineRelative(romfsRoot, mergedFile.Key));
                stream.Write(mergedFile.Value, 0, mergedFile.Value.Length);
            }

            foreach (var ipsFile in modResult.IpsFiles)
            {
                CopyFile(ipsFile.Value, sdRootDestination, CombineRelative(ipsRoot, ipsFile.Key));
            }

            if (modResult.ExeFsFiles.Count > 0)
            {
                var exeFsRoot = exeFsDestination == null ? $"luma/titles/{titleId}" : string.Empty;
                var exeFsTarget = exeFsDestination ?? sdRootDestination;

                foreach (var exeFsFile in modResult.ExeFsFiles)
                {
                    CopyFile(exeFsFile.Value, exeFsTarget, CombineRelative(exeFsRoot, exeFsFile.Key));
                }
            }
        }

        private static string CombineRelative(string root, string relativePath)
        {
            var normalizedRelative = relativePath.Replace('\\', '/').TrimStart('/');
            if (root.Length == 0)
            {
                return normalizedRelative;
            }

            return root.TrimEnd('/') + "/" + normalizedRelative;
        }

        private static void CopyFile(string sourcePath, IInstallDestination destination, string relativePath)
        {
            if (destination is FileSystemInstallDestination fsDestination)
            {
                fsDestination.CopyFile(sourcePath, relativePath);
                return;
            }

            using var sourceStream = File.OpenRead(sourcePath);
            using var destinationStream = destination.OpenWrite(relativePath);
            sourceStream.CopyTo(destinationStream);
        }
    }
}
