using YWML.Src.Loader;
using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Install
{
    public class CModInstaller
    {
        public async Task InstallAsync(
            string patchableFaPath,
            string faName,
            IReadOnlyList<(string Path, SExeFsMode ExeFsMode)> modsLeastToMostImportant,
            IModInstallTarget target,
            IProgress<string> status,
            IProgress<int> percent)
        {
            status.Report("Preparing files...");
            var result = await Task.Run(() => CLoader.ModifyFA(modsLeastToMostImportant, patchableFaPath));
            try
            {
                await target.InstallAsync(
                    stream => result.Archive.Save(stream),
                    faName,
                    result.RawFiles,
                    result.ExeFsFiles,
                    status,
                    percent);
            }
            finally
            {
                result.Archive.BaseStream.Close();
            }
        }
    }
}
