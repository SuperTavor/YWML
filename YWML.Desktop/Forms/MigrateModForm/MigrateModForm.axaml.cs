using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Newtonsoft.Json;
using YWML.Src.FAMerger;
using YWML.Src.Forms;
using YWML.Src.Loader.DataClasses;

namespace YWML
{
    public partial class MigrateModForm : Window
    {
        private string _modFolder = "";
        public string _romfsFolder = "";

        Stopwatch stopwatch = new Stopwatch();
        DispatcherTimer timer = new DispatcherTimer();

        public MigrateModForm()
        {
            InitializeComponent();
        }

        private void MigrateModForm_Load(object? sender, EventArgs e)
        {
            timer.Interval = TimeSpan.FromMilliseconds(100);
            timer.Tick += Timer_Tick;
        }
        private async Task<string?> SelectFolder(string desc)
        {
            return await CUiUtils.ChooseFolderAsync(this, desc);
        }
        private async void button1_Click(object? sender, RoutedEventArgs e)
        {
            var f = await SelectFolder("Select your mod folder (should contain an FA file or two");
            if (f != null)
            {
                _modFolder = f;
                modSelectedLbl.Text = new DirectoryInfo(_modFolder).Name + " selected.";
            }
        }

        private async void button3_Click(object? sender, RoutedEventArgs e)
        {
            var f = await SelectFolder("Select the game's original RomFS folder (should contain an FA file or two");
            if (f != null)
            {
                _romfsFolder = f;
                ogRomfsLabel.Text = new DirectoryInfo(_romfsFolder).Name + " selected.";
            }
            
        }
        private void Timer_Tick(object? sender, EventArgs e)
        {
            timeElapsedLabel.Text = $"Time Elapsed: {stopwatch.Elapsed:mm\\:ss\\.ff}";
        }
        private async Task<int> ExportDiffsIntoYWMLMod(string modpath)
        {
            stopwatch.Start();
            timer.Start();
            var proj = new CYwmlProject()
            {
                Name = modNameTextBox.Text,
                Author = modAuthorTextBox.Text,
                Version = modVersionTextBox.Text,
            };
            var merger = new CFAMerger(_modFolder, _romfsFolder);

            statusLabel.Text = "Status: Scanning files...";

            int result = await Task.Run(() => merger.GetDiffs());

            switch (result)
            {
                case 0:
                    statusLabel.Text = "Status: Processing results...";
                    await HandleYWMLProjFiles(modpath, merger, proj);
                    break;
                case 1:
                    stopwatch.Stop();
                    timer.Stop();
                    if (merger.ErrorMessage != null)
                    {
                        await CUiUtils.ShowMessageAsync(this, merger.ErrorMessage);
                    }
                    return 1;

            }

            return 0;
        }

        private async Task HandleYWMLProjFiles(string modpath, CFAMerger merger, CYwmlProject proj)
        {
            var projJson = JsonConvert.SerializeObject(proj);
            File.WriteAllText(Path.Combine(modpath, "ywml.json"), projJson);
            await CopyMovSnd(modpath);
            foreach (var f in merger.ChangedOrAddedFiles)
            {
                var modFilePath = Path.Combine(modpath, "include", f.FilePath.TrimStart('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(modFilePath)!);
                var modFile = merger.ModFAHandles[f.FAIdx].Directory.GetFileFromFullPath(f.FilePath);
                File.WriteAllBytes(modFilePath, modFile);
            }
            foreach (var handle in merger.ModFAHandles) handle.Close();
            stopwatch.Stop();
            timer.Stop();
        }
        void CopyDir(string src, string dst)
        {
            foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
            {
                var fileDst = Path.Combine(dst, Path.GetRelativePath(src, file));
                Directory.CreateDirectory(Path.GetDirectoryName(fileDst)!);
                File.Copy(file, fileDst, true);
            }
        }
        private async Task CopyMovSnd(string dst)
        {
            await Task.Run(() =>
            {
                foreach (var folder in Directory.GetDirectories(_modFolder))
                {
                    string dirName = new DirectoryInfo(folder).Name;
                    if (dirName.Equals("mov", StringComparison.OrdinalIgnoreCase) || dirName.Equals("snd", StringComparison.OrdinalIgnoreCase))
                    {
                        CopyDir(folder, Path.Combine(dst, dirName.ToLowerInvariant()));
                    }
                }
            });
        }
        private async void button2_Click(object? sender, RoutedEventArgs e)
        {
            stopwatch.Reset();
            timeElapsedLabel.Text = "Time elapsed: None";
            if (String.IsNullOrEmpty(modNameTextBox.Text)
                || String.IsNullOrEmpty(modAuthorTextBox.Text)
                || String.IsNullOrEmpty(modVersionTextBox.Text)
                || String.IsNullOrEmpty(_modFolder)
                || String.IsNullOrEmpty(_romfsFolder))
            {
                await CUiUtils.ShowMessageAsync(this, "Please fill out all the fields.");
                return;
            }

            await CUiUtils.ShowMessageAsync(this, "Please choose a folder where your mod will be saved.");
            string modpath = "";
            var fbd = await CUiUtils.ChooseFolderAsync(this, "Choose your output mod folder");
            if (fbd != null)
            {
                modpath = fbd;
            }
            button2.IsEnabled = false;
            button3.IsEnabled = false;
            button1.IsEnabled = false;
            modNameTextBox.IsEnabled = false;
            modAuthorTextBox.IsEnabled = false;
            modVersionTextBox.IsEnabled = false;
            int result = await ExportDiffsIntoYWMLMod(modpath);
            if (result == 0)
            {
                statusLabel.Text = "Status: Waiting on user";
                await CUiUtils.ShowMessageAsync(this, "Done!");
                button2.IsEnabled = true;
                button3.IsEnabled = true;
                button1.IsEnabled = true;
                modNameTextBox.IsEnabled = true;
                modAuthorTextBox.IsEnabled = true;
                modVersionTextBox.IsEnabled = true;
            }
            else 
            {
                this.Close();
            }
        }
    }
}
