using Avalonia.Controls;
using Avalonia.Interactivity;
using YWML.Src.Updates.DataClasses;

namespace YWML.Src.Forms
{
    public partial class UpdatePromptForm : Window
    {
        private SUpdateChoice _choice = SUpdateChoice.Later;

        public UpdatePromptForm()
        {
            InitializeComponent();
        }

        public UpdatePromptForm(SUpdateInfo update)
            : this()
        {
            messageLabel.Text = $"A new update is available! Do you want to install it right now?\r\n\r\nVersion {update.Version}";
        }

        public static async Task<SUpdateChoice> PromptAsync(Window owner, SUpdateInfo update)
        {
            var form = new UpdatePromptForm(update);
            await form.ShowDialog(owner);
            return form._choice;
        }

        private void installBtn_Click(object? sender, RoutedEventArgs e) => Finish(SUpdateChoice.InstallNow);

        private void laterBtn_Click(object? sender, RoutedEventArgs e) => Finish(SUpdateChoice.Later);

        private void neverBtn_Click(object? sender, RoutedEventArgs e) => Finish(SUpdateChoice.Never);

        private void Finish(SUpdateChoice choice)
        {
            _choice = choice;
            Close();
        }
    }
}
