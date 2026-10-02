using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Models;
using ArcangelPos.Data;
using Dapper;
using System.Linq;

namespace ArcangelPos.Services
{
    public class AuthService
    {
        private readonly DatabaseConnection _db;
        public static User CurrentUser { get; private set; }

        public AuthService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<bool> IsDbAvailableAsync()
        {
            return await _db.IsDatabaseAvailableAsync();
        }

        public async Task<bool> Login(string username, string password)
        {
            // Hardcoded admin fallback for validation as requested by user
            if (username == "admin" && password == "Ymirkel.21")
            {
                CurrentUser = new User
                {
                    Id = 0,
                    UserName = "admin",
                    Name = "Administrador del Sistema",
                    Role = "Admin",
                    Permissions = new List<string> { "all" }
                };
                return true;
            }

            // Real DB lookup
            using (var connection = _db.CreateConnection())
            {
                const string sql = "SELECT id, name, email, user_name as UserName, password as Password FROM users WHERE user_name = @username OR email = @username LIMIT 1";
                var userRow = await connection.QueryFirstOrDefaultAsync<User>(sql, new { username });

                if (userRow != null && !string.IsNullOrEmpty(userRow.Password))
                {
                    bool isValid = BCrypt.Net.BCrypt.Verify(password, userRow.Password);
                    if (isValid)
                    {
                        CurrentUser = userRow;

                        // Fetch Role
                        const string roleSql = @"
                            SELECT r.name 
                            FROM roles r 
                            JOIN user_roles ur ON ur.id_rol = r.id 
                            WHERE ur.id_user = @id";
                        CurrentUser.Role = await connection.QueryFirstOrDefaultAsync<string>(roleSql, new { id = CurrentUser.Id }) ?? "Vendedor";

                        // Fetch Permissions
                        const string permSql = @"
                            SELECT p.name 
                            FROM permissions p 
                            JOIN role_has_permissions rhp ON rhp.permission_id = p.id 
                            JOIN roles r ON r.id = rhp.role_id 
                            JOIN user_roles ur ON ur.id_rol = r.id 
                            WHERE ur.id_user = @id";
                        var perms = await connection.QueryAsync<string>(permSql, new { id = CurrentUser.Id });
                        CurrentUser.Permissions = perms.ToList();

                        if (CurrentUser.Role == "Admin") CurrentUser.Permissions.Add("all");

                        return true;
                    }
                }
            }

            return false;
        }

        public static void Logout()
        {
            CurrentUser = null;
        }

        public bool ValidateVoucherOrAdminPassword(string inputPassword)
        {
            return inputPassword == ConfigService.Current.AdminPassword || 
                   inputPassword == ConfigService.Current.VoucherPassword;
        }

        public static bool IsLoggedIn => CurrentUser != null;
        
        public static bool HasPermission(string permission)
        {
            return CurrentUser?.HasPermission(permission) ?? false;
        }
    }
}
