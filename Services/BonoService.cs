using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public class PagedBonoResult
    {
        public IEnumerable<Bono> Items { get; set; } = new List<Bono>();
        public int TotalItems { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalItems / Math.Max(1, PageSize));
    }

    public class BonoFilter
    {
        public string SearchCode { get; set; }
        public string Status { get; set; } // "TODOS", "VIGENTE", "USADO", "VENCIDO", "ANULADO"
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 25;
    }

    public class BonoService
    {
        private readonly DatabaseConnection _db;
        private static readonly Random _random = new Random();
        
        // Exclude I, L, O to prevent confusion. Also exclude 0 and 1 since they look like O and I/L.
        private const string CodeChars = "ABCDEFGHJKMNPQRSTVWXYZ23456789";

        public BonoService()
        {
            _db = new DatabaseConnection();
            EnsureTableExists();
        }

        private void EnsureTableExists()
        {
            using (var connection = _db.CreateConnection())
            {
                const string createSql = @"
                    CREATE TABLE IF NOT EXISTS bonos (
                        id INT AUTO_INCREMENT PRIMARY KEY,
                        codigo VARCHAR(50) UNIQUE NOT NULL,
                        tipo VARCHAR(20) NOT NULL,
                        valor DECIMAL(10,2) NOT NULL,
                        fecha_inicio DATETIME NULL,
                        fecha_fin DATETIME NULL,
                        status VARCHAR(20) DEFAULT 'ACTIVO',
                        id_sale_used BIGINT UNSIGNED NULL,
                        created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                        updated_at DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                    )";
                connection.Execute(createSql);

                // Create index on status, fecha_inicio, fecha_fin, created_at for fast paginated queries
                const string createIndexesSql = @"
                    CREATE INDEX IF NOT EXISTS idx_bonos_search ON bonos (codigo);
                    CREATE INDEX IF NOT EXISTS idx_bonos_status ON bonos (status, fecha_inicio, fecha_fin);
                ";
                try { connection.Execute(createIndexesSql); } catch { }

                // Ensure "Bono" exists in means_of_payment
                const string checkPaymentSql = @"
                    INSERT INTO means_of_payment (nombre, status, created_at, updated_at)
                    SELECT 'Bono', 1, NOW(), NOW()
                    FROM (SELECT 1) as tmp
                    WHERE NOT EXISTS (
                        SELECT 1 FROM means_of_payment WHERE LOWER(nombre) = 'bono'
                    )";
                connection.Execute(checkPaymentSql);
            }
        }

        public async Task<PagedBonoResult> GetPagedAsync(BonoFilter filter)
        {
            using (var connection = _db.CreateConnection())
            {
                var conditions = new List<string>();
                var parameters = new DynamicParameters();

                if (!string.IsNullOrWhiteSpace(filter.SearchCode))
                {
                    conditions.Add("codigo LIKE @SearchCode");
                    parameters.Add("SearchCode", $"%{filter.SearchCode.Trim()}%");
                }

                if (filter.DateFrom.HasValue)
                {
                    conditions.Add("created_at >= @DateFrom");
                    parameters.Add("DateFrom", filter.DateFrom.Value.Date);
                }

                if (filter.DateTo.HasValue)
                {
                    conditions.Add("created_at <= @DateTo");
                    parameters.Add("DateTo", filter.DateTo.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (!string.IsNullOrWhiteSpace(filter.Status) && filter.Status != "TODOS")
                {
                    switch (filter.Status.ToUpper())
                    {
                        case "VIGENTE":
                            conditions.Add("status = 'ACTIVO' AND (fecha_fin IS NULL OR fecha_fin >= NOW())");
                            break;
                        case "VENCIDO":
                            conditions.Add("status = 'ACTIVO' AND fecha_fin IS NOT NULL AND fecha_fin < NOW()");
                            break;
                        case "USADO":
                            conditions.Add("status = 'USADO'");
                            break;
                        case "ANULADO":
                            conditions.Add("status = 'ANULADO'");
                            break;
                    }
                }

                string whereClause = conditions.Count > 0 ? " WHERE " + string.Join(" AND ", conditions) : "";

                int pageSize = Math.Max(1, filter.PageSize);
                int page = Math.Max(1, filter.Page);
                int offset = (page - 1) * pageSize;

                string countSql = $"SELECT COUNT(*) FROM bonos{whereClause}";
                string dataSql = $"SELECT * FROM bonos{whereClause} ORDER BY created_at DESC LIMIT @Limit OFFSET @Offset";

                parameters.Add("Limit", pageSize);
                parameters.Add("Offset", offset);

                int totalItems = await connection.ExecuteScalarAsync<int>(countSql, parameters);
                var items = await connection.QueryAsync<Bono>(dataSql, parameters);

                return new PagedBonoResult
                {
                    Items = items,
                    TotalItems = totalItems,
                    Page = page,
                    PageSize = pageSize
                };
            }
        }

        public async Task<IEnumerable<Bono>> GetAllAsync()
        {
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryAsync<Bono>("SELECT * FROM bonos ORDER BY created_at DESC");
            }
        }

        public async Task<Bono> GetByCodeAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            using (var connection = _db.CreateConnection())
            {
                return await connection.QueryFirstOrDefaultAsync<Bono>(
                    "SELECT * FROM bonos WHERE UPPER(codigo) = @code", 
                    new { code = code.Trim().ToUpper() }
                );
            }
        }

        public async Task<bool> CancelBonoAsync(int id)
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = "UPDATE bonos SET status = 'ANULADO' WHERE id = @id AND status = 'ACTIVO'";
                int rows = await connection.ExecuteAsync(sql, new { id });
                return rows > 0;
            }
        }

        public async Task<int> GenerateCodesAsync(int count, string tipo, decimal valor, DateTime? fechaInicio, DateTime? fechaFin)
        {
            int generated = 0;
            using (var connection = _db.CreateConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            string code = "";
                            bool isUnique = false;
                            int attempts = 0;

                            // Ensure code is unique in database
                            while (!isUnique && attempts < 100)
                            {
                                attempts++;
                                code = GenerateRandomCode(8);
                                var existing = await connection.QueryFirstOrDefaultAsync<int>(
                                    "SELECT COUNT(*) FROM bonos WHERE codigo = @code", 
                                    new { code }, 
                                    transaction
                                );
                                if (existing == 0)
                                {
                                    isUnique = true;
                                }
                            }

                            if (!isUnique)
                            {
                                throw new Exception("No se pudo generar un código único de bono después de varios intentos.");
                            }

                            const string sql = @"
                                INSERT INTO bonos (codigo, tipo, valor, fecha_inicio, fecha_fin, status, created_at, updated_at) 
                                VALUES (@code, @tipo, @valor, @fechaInicio, @fechaFin, 'ACTIVO', NOW(), NOW())";
                            
                            await connection.ExecuteAsync(sql, new { code, tipo, valor, fechaInicio, fechaFin }, transaction);
                            generated++;
                        }
                        transaction.Commit();
                    }
                    catch (Exception)
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            return generated;
        }

        private string GenerateRandomCode(int length)
        {
            var chars = new char[length];
            for (int i = 0; i < length; i++)
            {
                chars[i] = CodeChars[_random.Next(CodeChars.Length)];
            }
            return new string(chars);
        }
    }
}
