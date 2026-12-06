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
