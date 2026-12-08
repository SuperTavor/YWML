using YWML.Src.Loader.DataClasses;

namespace YWML.Src.Install
{
    public interface IPluginModInstallTarget
    {
        Task InstallPluginAsync(
            string titleId,
            string pluginPath,
            SPluginModLoadResult modResult,
            IProgress<string> status,
            IProgress<int> percent,
            CancellationToken cancellationToken = default);
    }
}
