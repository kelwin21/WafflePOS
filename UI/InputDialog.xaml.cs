using System.Windows;

namespace ArcangelPos.UI
{
    public partial class InputDialog : Window
    {
        public string InputText { get; private set; }

        public InputDialog(string message, string defaultValue = "")
        {
            InitializeComponent();
            MessageText.Text = message;
            InputTextBox.Text = defaultValue;
            InputTextBox.Focus();
            InputTextBox.SelectAll();
        }

        private void Accept_Click(object sender, RoutedEventArgs e)
        {
            InputText = InputTextBox.Text;
            DialogResult = true;
        }
    }
}
