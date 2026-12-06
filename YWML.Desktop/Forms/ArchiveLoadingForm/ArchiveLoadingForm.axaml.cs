using Avalonia.Controls;
using Avalonia.Threading;

namespace YWML.Src.Forms
{
    public partial class ArchiveLoadingForm : Window
    {
        private bool _isClosed;

        public ArchiveLoadingForm()
        {
            InitializeComponent();
            Closed += (_, _) => _isClosed = true;
        }

        public ArchiveLoadingForm(string archiveName)
            : this()
        {
            statusLabel.Text = $"Loading {archiveName}...";
        }

        public void SetProgress(int percent)
        {
            if (_isClosed)
            {
                return;
            }

            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(() => SetProgress(percent));
                return;
            }

            progressBar.Value = Math.Clamp(percent, (int)progressBar.Minimum, (int)progressBar.Maximum);
        }

        public void SetStatus(string status)
        {
            if (_isClosed)
            {
                return;
            }

            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(() => SetStatus(status));
                return;
            }

            statusLabel.Text = status;
        }
    }
}
