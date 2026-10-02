using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class StoreService
    {
        private readonly DatabaseConnection _db;

        public StoreService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<Store>> GetAllAsync()
        {
            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Store>("SELECT id, nombre, nit FROM stores ORDER BY nombre");
        }

        public async Task<bool> SaveAsync(Store s)
        {
            using var connection = _db.CreateConnection();
            if (s.Id == 0)
            {
                const string sql = "INSERT INTO stores (nombre, nit, created_at, updated_at) VALUES (@Nombre, @Nit, NOW(), NOW())";
                return await connection.ExecuteAsync(sql, s) > 0;
            }
            else
            {
                const string sql = "UPDATE stores SET nombre = @Nombre, nit = @Nit, updated_at = NOW() WHERE id = @Id";
                return await connection.ExecuteAsync(sql, s) > 0;
            }
        }

        public async Task<bool> DeleteAsync(ulong id)
        {
            using var connection = _db.CreateConnection();
            return await connection.ExecuteAsync("DELETE FROM stores WHERE id = @id", new { id }) > 0;
        }
    }
}
