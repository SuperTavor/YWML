using YWML.Src.ConfigManager;
using YWML.Src.Loader;
using YWML.Src.Loader.DataClasses;
using YWML.Src.Plugin;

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
            IProgress<int> percent,
            bool? mergeXpck = null)
        {
            bool shouldMergeXpck = mergeXpck ?? CConfigManager.Cfg.EnableXpckMerging;
            status.Report("Preparing files...");
            var result = await Task.Run(() => CLoader.ModifyFA(modsLeastToMostImportant, patchableFaPath, shouldMergeXpck));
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

        public async Task InstallPluginAsync(
            string titleId,
            IReadOnlyList<(string Path, SExeFsMode ExeFsMode)> modsLeastToMostImportant,
            IPluginModInstallTarget target,
            CPluginService pluginService,
            IProgress<string> status,
            IProgress<int> percent,
            CancellationToken cancellationToken = default,
            bool? mergeXpck = null)
        {
            bool shouldMergeXpck = mergeXpck ?? CConfigManager.Cfg.EnableXpckMerging;
            var pluginPath = await pluginService.EnsurePluginAsync(titleId, status, percent, cancellationToken: cancellationToken);
            status.Report("Preparing files...");
            var result = await Task.Run(() => CLoader.BuildLoose(modsLeastToMostImportant, shouldMergeXpck), cancellationToken);
            await target.InstallPluginAsync(titleId, pluginPath, result, status, percent, cancellationToken);
        }
    }
}
