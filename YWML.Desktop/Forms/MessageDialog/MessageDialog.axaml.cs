using Avalonia.Controls;
using Avalonia.Interactivity;

namespace YWML.Src.Forms
{
    public partial class MessageDialog : Window
    {
        private bool _result;

        public MessageDialog()
        {
            InitializeComponent();
        }

        public MessageDialog(string message, string title, bool isYesNo, bool defaultNo)
            : this()
        {
            Title = title;
            messageTextBlock.Text = message;

            if (isYesNo)
            {
                okBtn.IsVisible = false;
                okBtn.IsDefault = false;
                yesBtn.IsVisible = true;
                noBtn.IsVisible = true;
                yesBtn.IsDefault = !defaultNo;
                noBtn.IsDefault = defaultNo;
                noBtn.IsCancel = true;
            }
            else
            {
                okBtn.IsCancel = true;
            }
        }

        public bool Result => _result;

        private void okBtn_Click(object? sender, RoutedEventArgs e)
        {
            _result = true;
            Close(true);
        }

        private void yesBtn_Click(object? sender, RoutedEventArgs e)
        {
            _result = true;
            Close(true);
        }

        private void noBtn_Click(object? sender, RoutedEventArgs e)
        {
            _result = false;
            Close(false);
        }
    }
}
