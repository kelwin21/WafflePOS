using System;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class UsersView : UserControl
    {
        private readonly UserService _userService;

        private User _selectedUser = null;

        public UsersView()
        {
            InitializeComponent();
            _userService = new UserService();
            LoadUsers();
            LoadRoles();
        }

        private async void LoadRoles()
        {
            CboRole.ItemsSource = await _userService.GetRoles();
        }

        private async void LoadUsers()
        {
            DataGridUsers.ItemsSource = await _userService.GetAll();
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text) || string.IsNullOrWhiteSpace(TxtUserName.Text))
            {
                MessageBox.Show("Nombre y Usuario son obligatorios.");
                return;
            }

            // Validación de usuario maestro
            if (TxtUserName.Text.Trim().ToLower() == "admin")
            {
                if (_selectedUser == null || _selectedUser.UserName.ToLower() != "admin")
                {
                    MessageBox.Show("El nombre de usuario 'admin' está reservado y no puede ser asignado a nuevos usuarios.");
                    return;
                }
            }

            var role = CboRole.SelectedItem as RoleModel;

            if (_selectedUser == null)
            {
                // Register mode
                if (string.IsNullOrWhiteSpace(TxtPassword.Password))
                {
                    MessageBox.Show("La contraseña es obligatoria para nuevos usuarios.");
                    return;
                }

                var user = new User
                {
                    Name = TxtName.Text,
                    Email = TxtEmail.Text,
                    UserName = TxtUserName.Text,
                    RoleId = role?.Id
                };

                bool success = await _userService.Create(user, TxtPassword.Password);
                if (success)
                {
                    MessageBox.Show("Usuario registrado correctamente.");
                    ClearForm();
                    LoadUsers();
                }
                else
                {
                    MessageBox.Show("Error al registrar usuario.");
                }
            }
            else
            {
                // Update mode
                _selectedUser.Name = TxtName.Text;
                _selectedUser.Email = TxtEmail.Text;
                _selectedUser.UserName = TxtUserName.Text;
                _selectedUser.RoleId = role?.Id;

                bool success = await _userService.Update(_selectedUser);
                if (success)
                {
                    MessageBox.Show("Usuario actualizado correctamente.");
                    ClearForm();
                    LoadUsers();
                }
                else
                {
                    MessageBox.Show("Error al actualizar usuario.");
                }
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            _selectedUser = (User)((Button)sender).DataContext;
            TxtName.Text = _selectedUser.Name;
            TxtEmail.Text = _selectedUser.Email;
            TxtUserName.Text = _selectedUser.UserName;
            
            // Seleccionar el rol en el combo
            if (_selectedUser.RoleId.HasValue)
            {
                foreach (RoleModel item in CboRole.Items)
                {
                    if (item.Id == _selectedUser.RoleId.Value)
                    {
                        CboRole.SelectedItem = item;
                        break;
                    }
                }
            }
            else
            {
                CboRole.SelectedItem = null;
            }
            
            BtnAction.Content = "ACTUALIZAR";
            BtnCancel.Visibility = Visibility.Visible;
            BtnChangePass.Visibility = Visibility.Visible;
            TxtPassword.Password = "";
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var user = (User)((Button)sender).DataContext;
            
            if (user.UserName.ToLower() == "admin")
            {
                MessageBox.Show("El usuario maestro 'admin' es vital para el sistema y no puede ser eliminado.");
                return;
            }

            if (MessageBox.Show($"¿Está seguro de eliminar al usuario {user.UserName}?", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                bool success = await _userService.Delete((int)user.Id);
                if (success)
                {
                    MessageBox.Show("Usuario eliminado.");
                    LoadUsers();
                }
            }
        }

        private async void BtnChangePass_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            // Restricción de cambio de clave para admin
            if (_selectedUser.UserName.ToLower() == "admin")
            {
                if (AuthService.CurrentUser.UserName.ToLower() != "admin")
                {
                    MessageBox.Show("Seguridad: Solo el usuario 'admin' puede gestionar su propia contraseña.");
                    return;
                }
            }

            if (string.IsNullOrWhiteSpace(TxtPassword.Password))
            {
                MessageBox.Show("Ingrese la nueva contraseña.");
                return;
            }

            bool success = await _userService.UpdatePassword((int)_selectedUser.Id, TxtPassword.Password);
            if (success)
            {
                MessageBox.Show("Contraseña actualizada.");
                TxtPassword.Password = "";
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            ClearForm();
        }

        private void ClearForm()
        {
            _selectedUser = null;
            TxtName.Text = "";
            TxtEmail.Text = "";
            TxtUserName.Text = "";
            TxtPassword.Password = "";
            CboRole.SelectedItem = null;
            BtnAction.Content = "REGISTRAR";
            BtnCancel.Visibility = Visibility.Collapsed;
            BtnChangePass.Visibility = Visibility.Collapsed;
        }
    }
}
