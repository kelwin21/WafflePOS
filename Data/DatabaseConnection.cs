using System;
using MySqlConnector;
using System.Data;
using ArcangelPos.Services;

namespace ArcangelPos.Data
{
    public class DatabaseConnection
    {
        private readonly string _connectionString;

        public DatabaseConnection()
        {
            // Habilitar mapeo de snake_case a PascalCase automáticamente
            Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

            var cfg = ConfigService.Current;
            string pwd = SecureStore.Unprotect(cfg.DbPassword);
            string dbName = string.IsNullOrWhiteSpace(cfg.DbName) ? "pos_waffles" : cfg.DbName;
            _connectionString = $"Server={cfg.DbIp};Port={cfg.DbPort};Database={dbName};Uid={cfg.DbUser};Pwd={pwd};SslMode=None;";
        }

        public IDbConnection CreateConnection()
        {
            return new MySqlConnection(_connectionString);
        }

        public async System.Threading.Tasks.Task<bool> IsDatabaseAvailableAsync()
        {
            try
            {
                var builder = new MySqlConnectionStringBuilder(_connectionString)
                {
                    ConnectionTimeout = 3
                };
                using var conn = new MySqlConnection(builder.ConnectionString);
                await conn.OpenAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
