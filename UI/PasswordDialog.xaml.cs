using System.Windows;

namespace ArcangelPos.UI
{
    public partial class PasswordDialog : Window
    {
        public string Password => TxtPass.Password;

        public PasswordDialog()
        {
            InitializeComponent();
            TxtPass.Focus();
        }

        private void BtnAccept_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
