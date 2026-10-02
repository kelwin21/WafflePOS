using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class SecurityService
    {
        private readonly DatabaseConnection _db;

        public SecurityService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<Role>> GetRoles()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<Role>("SELECT * FROM roles");
            }
        }

        public async Task<IEnumerable<Permission>> GetPermissionsByRole(int roleId)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"
                    SELECT p.*, (CASE WHEN rhp.permission_id IS NOT NULL THEN 1 ELSE 0 END) as IsAssigned
                    FROM permissions p
                    LEFT JOIN role_has_permissions rhp ON rhp.permission_id = p.id AND rhp.role_id = @roleId";
                return await connection.QueryAsync<Permission>(sql, new { roleId });
            }
        }

        public async Task<bool> SavePermissions(int roleId, List<int> permissionIds)
        {
            using (var connection = _db.CreateConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        await connection.ExecuteAsync("DELETE FROM role_has_permissions WHERE role_id = @roleId", new { roleId }, transaction);
                        
                        foreach (var pId in permissionIds)
                        {
                            await connection.ExecuteAsync(
                                "INSERT INTO role_has_permissions (permission_id, role_id) VALUES (@pId, @roleId)", 
                                new { pId, roleId }, transaction);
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
    }
}
