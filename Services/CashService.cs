using System;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class CashService
    {
        private readonly DatabaseConnection _db;

        public CashService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<bool> IsCajaOpenToday()
        {
            using (var connection = _db.CreateConnection())
            {
                // Check if there is a record for today where closure is 0 (or just any record for today if the app requires it once per day)
                const string sql = "SELECT COUNT(*) FROM caja WHERE DATE(fecha) = CURDATE()";
                int count = await connection.ExecuteScalarAsync<int>(sql);
                return count > 0;
            }
        }

        public async Task<bool> OpenCaja(decimal amount)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"INSERT INTO caja (initial, closure, fecha, created_at, updated_at) 
                                    VALUES (@amount, 0, NOW(), NOW(), NOW())";
                int rows = await connection.ExecuteAsync(sql, new { amount });
                return rows > 0;
            }
        }

        public async Task<decimal> GetCurrentInitial()
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "SELECT initial FROM caja WHERE DATE(fecha) = CURDATE() ORDER BY id DESC LIMIT 1";
                return await connection.ExecuteScalarAsync<decimal>(sql);
            }
        }

        public async Task<bool> CloseCaja(decimal amount)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"UPDATE caja SET closure = @amount, updated_at = NOW() 
                                    WHERE DATE(fecha) = CURDATE() AND closure = 0 
                                    ORDER BY id DESC LIMIT 1";
                int rows = await connection.ExecuteAsync(sql, new { amount });
                return rows > 0;
            }
        }
    }
}
