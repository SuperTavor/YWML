using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace YWML.Src.Forms
{
    public static class CUiUtils
    {
        public static async Task<string?> ChooseFolderAsync(Window owner, string description)
        {
            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = description,
                AllowMultiple = false,
            });

            return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        }

        public static async Task<IReadOnlyList<string>> ChooseFoldersAsync(Window owner, string description)
        {
            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = description,
                AllowMultiple = true,
            });

            return folders
                .Select(folder => folder.TryGetLocalPath())
                .OfType<string>()
                .ToList();
        }

        public static async Task<IReadOnlyList<string>> ChooseArchiveFilesAsync(Window owner, string title)
        {
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = true,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("YWML mod archive (*.zip;*.7z)")
                    {
                        Patterns = new[] { "*.zip", "*.7z" },
                    },
                },
            });

            return files
                .Select(file => file.TryGetLocalPath())
                .OfType<string>()
                .ToList();
        }

        public static async Task ShowMessageAsync(Window? owner, string message, string title = "YWML")
        {
            var dialog = new MessageDialog(message, title, isYesNo: false, defaultNo: false);
            if (owner != null)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                var tcs = new TaskCompletionSource();
                dialog.Closed += (_, _) => tcs.TrySetResult();
                dialog.Show();
                await tcs.Task;
            }
        }

        public static async Task<bool> ShowConfirmAsync(
            Window owner,
            string message,
            string title = "YWML",
            bool defaultNo = false)
        {
            var dialog = new MessageDialog(message, title, isYesNo: true, defaultNo: defaultNo);
            return await dialog.ShowDialog<bool>(owner);
        }
    }
}
