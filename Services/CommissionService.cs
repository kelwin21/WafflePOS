using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class CommissionService
    {
        private readonly DatabaseConnection _db;

        public CommissionService()
        {
            _db = new DatabaseConnection();
            EnsureTableExists();
        }

        private void EnsureTableExists()
        {
            using (var connection = _db.CreateConnection())
            {
                const string createSql = @"
                    CREATE TABLE IF NOT EXISTS commission_settings (
                        id INT AUTO_INCREMENT PRIMARY KEY,
                        tipo VARCHAR(50) DEFAULT 'POR_VENTA',
                        minimo_cantidad INT DEFAULT 0,
                        minimo_valor DECIMAL(10,2) DEFAULT 0,
                        valor_comision DECIMAL(10,2) DEFAULT 0,
                        es_porcentaje BOOLEAN DEFAULT FALSE
                    )";
                connection.Execute(createSql);

                // Insert default if empty
                var count = connection.QueryFirstOrDefault<int>("SELECT COUNT(*) FROM commission_settings");
                if (count == 0)
                {
                    connection.Execute("INSERT INTO commission_settings (tipo, minimo_cantidad, minimo_valor, valor_comision, es_porcentaje) VALUES ('POR_VENTA', 0, 0, 0, 0)");
                }
            }
        }

        public async Task<CommissionSetting> GetSettingsAsync()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<CommissionSetting>("SELECT * FROM commission_settings LIMIT 1");
            }
        }

        public async Task<bool> SaveSettingsAsync(CommissionSetting settings)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"
                    UPDATE commission_settings 
                    SET tipo = @Tipo, 
                        minimo_cantidad = @MinimoCantidad, 
                        minimo_valor = @MinimoValor, 
                        valor_comision = @ValorComision, 
                        es_porcentaje = @EsPorcentaje 
                    WHERE id = @Id";
                
                int rows = await connection.ExecuteAsync(sql, settings);
                return rows > 0;
            }
        }
    }
}
