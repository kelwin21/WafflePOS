using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;

namespace ArcangelPos.Services
{
    public class PartnerService
    {
        private readonly DatabaseConnection _db;
        private static bool _tableEnsured = false;

        public PartnerService()
        {
            _db = new DatabaseConnection();
            EnsureTable();
        }

        private void EnsureTable()
        {
            if (_tableEnsured) return;
            try
            {
                using var connection = _db.CreateConnection();
                connection.Open();
                connection.Execute(@"
                    CREATE TABLE IF NOT EXISTS partners (
                        id INT AUTO_INCREMENT PRIMARY KEY,
                        name VARCHAR(120) NOT NULL,
                        percentage DECIMAL(5,2) NOT NULL DEFAULT 0,
                        active TINYINT(1) NOT NULL DEFAULT 1,
                        created_at DATETIME DEFAULT CURRENT_TIMESTAMP
                    );");
                _tableEnsured = true;
            }
            catch { }
        }

        public async Task<IEnumerable<Partner>> GetPartnersAsync()
        {
            using var connection = _db.CreateConnection();
            return await connection.QueryAsync<Partner>(
                "SELECT id, name, percentage, active, created_at FROM partners WHERE active = 1 ORDER BY name");
        }

        public async Task<bool> SavePartnerAsync(Partner partner)
        {
            using var connection = _db.CreateConnection();
            if (partner.Id == 0)
            {
                int rows = await connection.ExecuteAsync(
                    "INSERT INTO partners (name, percentage, active) VALUES (@Name, @Percentage, 1)",
                    partner);
                return rows > 0;
            }
            else
            {
                int rows = await connection.ExecuteAsync(
                    "UPDATE partners SET name = @Name, percentage = @Percentage WHERE id = @Id",
                    partner);
                return rows > 0;
            }
        }

        public async Task<bool> DeletePartnerAsync(int id)
        {
            using var connection = _db.CreateConnection();
            int rows = await connection.ExecuteAsync("UPDATE partners SET active = 0 WHERE id = @Id", new { Id = id });
            return rows > 0;
        }

        public async Task<ProfitSummary> GetProfitSummaryAsync(DateTime from, DateTime to)
        {
            using var connection = _db.CreateConnection();
            var dateFrom = from.Date;
            var dateTo = to.Date.AddDays(1).AddSeconds(-1);

            var summary = new ProfitSummary();

            var salesData = await connection.QueryFirstOrDefaultAsync<(decimal Total, int Count)>(
                @"SELECT COALESCE(SUM(precio_total), 0) AS Total, COUNT(*) AS Count
                  FROM sales
                  WHERE created_at BETWEEN @dateFrom AND @dateTo",
                new { dateFrom, dateTo });

            summary.TotalSales = salesData.Total;
            summary.SalesCount = salesData.Count;

            try
            {
                summary.TotalCost = await connection.ExecuteScalarAsync<decimal>(
                    @"SELECT COALESCE(SUM(sp.cantidad * COALESCE(p.cost_price, 0)), 0)
                      FROM sales_products sp
                      INNER JOIN sales s ON sp.id_sale = s.id
                      LEFT JOIN products p ON sp.id_product = p.id
                      WHERE s.created_at BETWEEN @dateFrom AND @dateTo",
                    new { dateFrom, dateTo });
            }
            catch
            {
                summary.TotalCost = 0;
            }

            try
            {
                summary.TotalReturns = await connection.ExecuteScalarAsync<decimal>(
                    @"SELECT COALESCE(SUM(amount), 0)
                      FROM returns
                      WHERE created_at BETWEEN @dateFrom AND @dateTo",
                    new { dateFrom, dateTo });
            }
            catch
            {
                summary.TotalReturns = 0;
            }

            return summary;
        }
    }
}
