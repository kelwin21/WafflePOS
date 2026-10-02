using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class RolesPermissionsView : UserControl
    {
        private readonly SecurityService _securityService;

        public RolesPermissionsView()
        {
            InitializeComponent();
            _securityService = new SecurityService();
            LoadRoles();
        }

        private async void LoadRoles()
        {
            ListRoles.ItemsSource = await _securityService.GetRoles();
        }

        private async void ListRoles_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ListRoles.SelectedItem is Role selectedRole)
            {
                ListPermissions.ItemsSource = await _securityService.GetPermissionsByRole(selectedRole.Id);
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (ListRoles.SelectedItem is Role selectedRole)
            {
                var assignedPermissions = ListPermissions.Items.Cast<Permission>()
                    .Where(p => p.IsAssigned)
                    .Select(p => p.Id)
                    .ToList();

                bool success = await _securityService.SavePermissions(selectedRole.Id, assignedPermissions);
                if (success)
                {
                    MessageBox.Show("Permisos actualizados correctamente");
                }
                else
                {
                    MessageBox.Show("Error al actualizar permisos");
                }
            }
            else
            {
                MessageBox.Show("Seleccione un rol primero");
            }
        }
    }
}
