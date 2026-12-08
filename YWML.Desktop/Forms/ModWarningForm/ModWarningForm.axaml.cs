using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.Loader.DataClasses;
using YWML.Src.Warnings.DataClasses;

namespace YWML.Src.Forms
{
    public partial class ModWarningForm : Window
    {
        private SExeFsMode? _choice;

        public ModWarningForm()
        {
            InitializeComponent();
        }

        public ModWarningForm(SModWarning warning)
            : this()
        {
            titleLabel.Text = warning.Title.ToUpperInvariant();
            messageLabel.Text = warning.Message;
        }

        public static async Task<SExeFsMode?> ShowChoiceAsync(Window owner, SModWarning warning)
        {
            var form = new ModWarningForm(warning);
            await form.ShowDialog(owner);
            return form._choice;
        }

        private void continueValidBtn_Click(object? sender, RoutedEventArgs e) => Finish(SExeFsMode.ValidOnly);

        private void continueAllBtn_Click(object? sender, RoutedEventArgs e) => Finish(SExeFsMode.All);

        private void cancelBtn_Click(object? sender, RoutedEventArgs e) => Finish(null);

        private void Finish(SExeFsMode? choice)
        {
            _choice = choice;
            Close();
        }
    }
}
