using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class SocialNetworkService
    {
        private readonly DatabaseConnection _db;

        public SocialNetworkService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<SocialNetwork>> GetAllAsync()
        {
            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<SocialNetwork>("SELECT id, red, cuenta FROM social_networks ORDER BY red");
        }

        public async Task<bool> SaveAsync(SocialNetwork sn)
        {
            using var connection = _db.CreateConnection();
            if (sn.Id == 0)
            {
                const string sql = "INSERT INTO social_networks (red, cuenta, id_store, created_at, updated_at) VALUES (@Red, @Cuenta, 1, NOW(), NOW())";
                return await connection.ExecuteAsync(sql, sn) > 0;
            }
            else
            {
                const string sql = "UPDATE social_networks SET red = @Red, cuenta = @Cuenta, updated_at = NOW() WHERE id = @Id";
                return await connection.ExecuteAsync(sql, sn) > 0;
            }
        }

        public async Task<bool> DeleteAsync(ulong id)
        {
            using var connection = _db.CreateConnection();
            return await connection.ExecuteAsync("DELETE FROM social_networks WHERE id = @id", new { id }) > 0;
        }
    }
}
