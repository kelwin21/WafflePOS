using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;

namespace ArcangelPos.Services
{
    public class PaymentService
    {
        private readonly DatabaseConnection _db;

        public PaymentService()
        {
            _db = new DatabaseConnection();
        }

        private static bool _columnChecked = false;
        private static readonly object _columnLock = new object();

        private static void EnsureColumnExists(System.Data.IDbConnection conn)
        {
            if (_columnChecked) return;
            lock (_columnLock)
            {
                if (_columnChecked) return;
                try
                {
                    var exists = conn.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'means_of_payment' AND COLUMN_NAME = 'comision_porcentaje'");
                    if (exists == 0)
                    {
                        conn.Execute("ALTER TABLE means_of_payment ADD COLUMN comision_porcentaje DECIMAL(5,2) NOT NULL DEFAULT 0.00");
                    }
                }
                catch { }
                _columnChecked = true;
            }
        }

        public async Task<IEnumerable<MeansOfPayment>> GetMeansOfPaymentAsync()
        {
            using var connection = _db.CreateConnection();
            EnsureColumnExists(connection);
            return await connection.QueryAsync<MeansOfPayment>("SELECT id, nombre, status, IFNULL(comision_porcentaje, 0) as ComisionPorcentaje FROM means_of_payment WHERE status = 1");
        }

        public async Task<IEnumerable<MeansOfPayment>> GetAllAsync()
        {
            using var connection = _db.CreateConnection();
            EnsureColumnExists(connection);
            return await connection.QueryAsync<MeansOfPayment>("SELECT id, nombre, status, IFNULL(comision_porcentaje, 0) as ComisionPorcentaje FROM means_of_payment ORDER BY nombre");
        }

        public async Task<bool> SaveAsync(MeansOfPayment p)
        {
            using var connection = _db.CreateConnection();
            EnsureColumnExists(connection);
            if (p.Id == 0)
            {
                const string sql = "INSERT INTO means_of_payment (nombre, status, comision_porcentaje, created_at, updated_at) VALUES (@Nombre, 1, @ComisionPorcentaje, NOW(), NOW())";
                return await connection.ExecuteAsync(sql, p) > 0;
            }
            else
            {
                const string sql = "UPDATE means_of_payment SET nombre = @Nombre, comision_porcentaje = @ComisionPorcentaje, updated_at = NOW() WHERE id = @Id";
                return await connection.ExecuteAsync(sql, p) > 0;
            }
        }

        public async Task<bool> UpdateStatusAsync(ulong id, int status)
        {
            using var connection = _db.CreateConnection();
            EnsureColumnExists(connection);
            const string sql = "UPDATE means_of_payment SET status = @status, updated_at = NOW() WHERE id = @id";
            return await connection.ExecuteAsync(sql, new { id, status }) > 0;
        }
    }
}
