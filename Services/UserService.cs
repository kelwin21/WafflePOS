using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;
using BCrypt.Net;

namespace ArcangelPos.Services
{
    public class UserService
    {
        private readonly DatabaseConnection _db;

        public UserService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<User>> GetAll()
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"
                    SELECT u.id, u.name, u.email, u.user_name as UserName, r.id as RoleId, r.name as Role 
                    FROM users u
                    LEFT JOIN user_roles ur ON u.id = ur.id_user
                    LEFT JOIN roles r ON ur.id_rol = r.id";
                return await connection.QueryAsync<User>(sql);
            }
        }

        public async Task<IEnumerable<RoleModel>> GetRoles()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<RoleModel>("SELECT id, name FROM roles");
            }
        }

        public async Task<bool> Create(User u, string rawPassword)
        {
            using (var connection = _db.CreateConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        const string sql = "INSERT INTO users (name, email, user_name, password, created_at, updated_at) VALUES (@Name, @Email, @UserName, @Password, NOW(), NOW()); SELECT LAST_INSERT_ID();";
                        u.Password = BCrypt.Net.BCrypt.HashPassword(rawPassword);
                        int userId = await connection.ExecuteScalarAsync<int>(sql, u, transaction);

                        if (u.RoleId.HasValue)
                        {
                            const string roleSql = "INSERT INTO user_roles (id_user, id_rol, created_at, updated_at) VALUES (@userId, @roleId, NOW(), NOW())";
                            await connection.ExecuteAsync(roleSql, new { userId, roleId = u.RoleId.Value }, transaction);
                        }

                        transaction.Commit();
                        return true;
                    }
                    catch
                    {
                        transaction.Rollback();
                        return false;
                    }
                }
            }
        }

        public async Task<bool> Update(User u)
        {
            using (var connection = _db.CreateConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        const string sql = "UPDATE users SET name = @Name, email = @Email, user_name = @UserName, updated_at = NOW() WHERE id = @Id";
                        await connection.ExecuteAsync(sql, u, transaction);

                        if (u.RoleId.HasValue)
                        {
                            // Delete old and insert new (or update if exists)
                            await connection.ExecuteAsync("DELETE FROM user_roles WHERE id_user = @id", new { id = u.Id }, transaction);
                            const string roleSql = "INSERT INTO user_roles (id_user, id_rol, created_at, updated_at) VALUES (@userId, @roleId, NOW(), NOW())";
                            await connection.ExecuteAsync(roleSql, new { userId = u.Id, roleId = u.RoleId.Value }, transaction);
                        }

                        transaction.Commit();
                        return true;
                    }
                    catch
                    {
                        transaction.Rollback();
                        return false;
                    }
                }
            }
        }

        public async Task<bool> UpdatePassword(int userId, string newPassword)
        {
            using (var connection = _db.CreateConnection())
            {
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
                const string sql = "UPDATE users SET password = @hashedPassword, updated_at = NOW() WHERE id = @userId";
                int rows = await connection.ExecuteAsync(sql, new { userId, hashedPassword });
                return rows > 0;
            }
        }

        public async Task<bool> Delete(int id)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "DELETE FROM users WHERE id = @id; DELETE FROM user_roles WHERE id_user = @id;";
                int rows = await connection.ExecuteAsync(sql, new { id });
                return rows > 0;
            }
        }
    }

    public class RoleModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }
}
