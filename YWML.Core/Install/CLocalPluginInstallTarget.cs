using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Install
{
    public class CLocalPluginInstallTarget : IPluginModInstallTarget
    {
        private readonly IInstallDestination _sdRootDestination;
        private readonly IInstallDestination? _exeFsDestination;

        public CLocalPluginInstallTarget(IInstallDestination sdRootDestination, IInstallDestination? exeFsDestination = null)
        {
            _sdRootDestination = sdRootDestination;
            _exeFsDestination = exeFsDestination;
        }

        public async Task InstallPluginAsync(
            string titleId,
            string pluginPath,
            SPluginModLoadResult modResult,
            IProgress<string> status,
            IProgress<int> percent,
            CancellationToken cancellationToken = default)
        {
            status.Report("Installing files...");
            await Task.Run(() => CModInstallBuilder.BuildPlugin(_sdRootDestination, titleId, pluginPath, modResult, _exeFsDestination), cancellationToken);
            percent.Report(100);
        }
    }
}
