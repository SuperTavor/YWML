using YWML.Src.Utils.Tinifan.ArchiveL5.Level5.Archive.ARC0;
using YWML.Src.Utils.Tinifan.ArchiveL5.Tools;

namespace YWML.Src.Utils.Arc0Ex
{
    public class CARC0Ex : ARC0
    {
        public CARC0Ex(Stream stream) : base(stream)
        {
        }

        public void AddOrReplace(string filePath, byte[] data)
        {
            AddOrReplace(filePath, new SubMemoryStream(data));
        }

        public void AddOrReplace(string filePath, SubMemoryStream data)
        {
            var parts = filePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return;
            }

            VirtualDirectory currentDirectory = this.Directory;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                var targetFolder = parts[i];
                var nextFolder = currentDirectory.GetFolder(targetFolder);
                if (nextFolder == null)
                {
                    nextFolder = new VirtualDirectory(targetFolder);
                    currentDirectory.AddFolder(nextFolder);
                }

                currentDirectory = nextFolder;
            }

            currentDirectory.AddFile(parts[^1], data);
        }
    }
}
