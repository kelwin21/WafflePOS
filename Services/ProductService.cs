using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;
using System.Linq;

namespace ArcangelPos.Services
{
    public class ProductService
    {
        private readonly DatabaseConnection _db;
        private static bool _columnsEnsured = false;

        public ProductService()
        {
            _db = new DatabaseConnection();
            EnsureColumns();
        }

        private void EnsureColumns()
        {
            if (_columnsEnsured) return;
            try
            {
                using var connection = _db.CreateConnection();
                connection.Open();
                var alters = new[]
                {
                    "ALTER TABLE products ADD COLUMN category VARCHAR(60) NULL",
                    "ALTER TABLE products ADD COLUMN cost_price DECIMAL(12,2) NOT NULL DEFAULT 0",
                    "ALTER TABLE products ADD COLUMN min_stock INT NOT NULL DEFAULT 5"
                };
                foreach (var sql in alters)
                {
                    try { connection.Execute(sql); } catch { /* La columna ya existe */ }
                }
                _columnsEnsured = true;
            }
            catch { }
        }

        public async Task<IEnumerable<Product>> GetAllProductsAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            string sql = "SELECT * FROM products WHERE id_store = @StoreId";
            return await connection.QueryAsync<Product>(sql, new { StoreId = storeId });
        }

        public async Task<IEnumerable<Product>> SearchProductsAsync(string searchTerm, int storeId)
        {
            using var connection = _db.CreateConnection();
            string sql = "SELECT * FROM products WHERE name LIKE @Search AND id_store = @StoreId";
            return await connection.QueryAsync<Product>(sql, new { Search = $"%{searchTerm}%", StoreId = storeId });
        }

        public async Task<bool> UpdateStockAsync(ulong productId, int newQuantity)
        {
            using var connection = _db.CreateConnection();
            string sql = "UPDATE products SET quantity_old = quantity, quantity = @Quantity, updated_at = NOW() WHERE id = @Id";
            int rows = await connection.ExecuteAsync(sql, new { Quantity = newQuantity, Id = productId });
            return rows > 0;
        }

        public async Task<int> UpdateNegativeStocksToZeroAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            // Solo corrige los que tienen stock negativo; quantity_old guarda el valor negativo previo
            string sql = @"
                UPDATE products 
                SET quantity_old = quantity, quantity = 0, updated_at = NOW() 
                WHERE id_store = @StoreId AND quantity < 0";
            return await connection.ExecuteAsync(sql, new { StoreId = storeId });
        }

        public async Task<ulong> CreateProductAsync(Product p)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                INSERT INTO products (name, quantity, price_sale, category, cost_price, min_stock, id_store, created_at, updated_at)
                VALUES (@Name, @Quantity, @PriceSale, @Category, @CostPrice, @MinStock, @IdStore, NOW(), NOW());
                SELECT LAST_INSERT_ID();";
            return await connection.ExecuteScalarAsync<ulong>(sql, p);
        }

        public async Task<bool> UpdateProductAsync(Product p)
        {
            using var connection = _db.CreateConnection();
            string sql = "UPDATE products SET name = @Name, price_sale = @PriceSale, category = @Category, cost_price = @CostPrice, min_stock = @MinStock, updated_at = NOW() WHERE id = @Id";
            int rows = await connection.ExecuteAsync(sql, new { p.Name, p.PriceSale, p.Category, p.CostPrice, p.MinStock, p.Id });
            return rows > 0;
        }
    }
}
