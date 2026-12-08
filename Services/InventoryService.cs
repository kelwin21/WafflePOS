using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;
using System.Data;
using System.Linq;

namespace ArcangelPos.Services
{
    public class InventoryService
    {
        private readonly DatabaseConnection _db;

        public InventoryService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<Provider>> GetProvidersAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT * FROM providers 
                WHERE id_store = @StoreId OR id_store IS NULL
                ORDER BY CASE WHEN LOWER(nombre) = 'n/a' THEN 0 ELSE 1 END, nombre ASC";
            return await connection.QueryAsync<Provider>(sql, new { StoreId = storeId });
        }

        public async Task<ulong> CreateProviderAsync(string name, int storeId)
        {
            using var connection = _db.CreateConnection();
            // No duplicar si ya existe el mismo nombre
            var existing = await connection.QueryFirstOrDefaultAsync<ulong?>(
                "SELECT id FROM providers WHERE LOWER(nombre) = LOWER(@Name) LIMIT 1", new { Name = name });
            if (existing.HasValue) return existing.Value;

            string sql = @"
                INSERT INTO providers (id_store, nombre, created_at, updated_at)
                VALUES (@StoreId, @Name, NOW(), NOW());
                SELECT LAST_INSERT_ID();";
            return await connection.ExecuteScalarAsync<ulong>(sql, new { StoreId = storeId, Name = name });
        }

        public async Task<ulong> CreateStockHeaderAsync(string description, int storeId)
        {
            using var connection = _db.CreateConnection();
            string sql = "INSERT INTO stocks (description, id_store, status, created_at, updated_at) VALUES (@Desc, @StoreId, 0, NOW(), NOW()); SELECT LAST_INSERT_ID();";
            return await connection.ExecuteScalarAsync<ulong>(sql, new { Desc = description, StoreId = storeId });
        }

        public async Task ProcessInventoryEntryAsync(ulong stockId, List<StockDetailModel> items, int storeId)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                foreach (var item in items)
                {
                    ulong productId = item.IdProduct;

                    // Si el producto no existe (Id == 0), crearlo con stock infinito y categoría
                    if (productId == 0)
                    {
                        string insertProdSql = @"
                            INSERT INTO products (name, quantity, price_sale, category, min_stock, id_store, created_at, updated_at)
                            VALUES (@Name, 999999, @Price, @Category, 0, @StoreId, NOW(), NOW());
                            SELECT LAST_INSERT_ID();";
                        productId = await connection.ExecuteScalarAsync<ulong>(insertProdSql, new { 
                            Name = item.ProductName, 
                            Price = item.PriceSale.ToString(),
                            Category = string.IsNullOrWhiteSpace(item.Category) ? "Otros" : item.Category,
                            StoreId = storeId 
                        }, transaction);
                    }

                    // 1. Insertar detalle
                    string detailSql = @"
                        INSERT INTO stock_details (id_store, id_stock, id_product, quantity, price_buy, price_sale, id_provider, iva, created_at, updated_at)
                        VALUES (@IdStore, @IdStock, @IdProduct, @Quantity, @PriceBuy, @PriceSale, @IdProvider, @Iva, NOW(), NOW())";
                    
                    await connection.ExecuteAsync(detailSql, new {
                        IdStore = storeId,
                        IdStock = (int)stockId,
                        IdProduct = productId,
                        Quantity = item.Quantity,
                        PriceBuy = item.PriceBuy.ToString(),
                        PriceSale = item.PriceSale.ToString(),
                        IdProvider = item.IdProvider,
                        Iva = 0
                    }, transaction);

                    // 2. Actualizar producto (mantener stock infinito y actualizar precio/categoría)
                    string prodSql = @"
                        UPDATE products 
                        SET price_sale = @Price,
                            category = COALESCE(@Category, category),
                            updated_at = NOW() 
                        WHERE id = @Id";
                    await connection.ExecuteAsync(prodSql, new { Price = item.PriceSale.ToString(), Category = item.Category, Id = productId }, transaction);
                }

                // 3. Marcar stock como procesado
                await connection.ExecuteAsync("UPDATE stocks SET status = 1, updated_at = NOW() WHERE id = @Id", new { Id = stockId }, transaction);

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }

    public class Provider
    {
        public ulong Id { get; set; }
        public string Nombre { get; set; }
    }

    public class StockDetailModel
    {
        public ulong IdProduct { get; set; }
        public string ProductName { get; set; }
        public int Quantity { get; set; }
        public decimal PriceBuy { get; set; }
        public decimal PriceSale { get; set; }
        public int IdProvider { get; set; }
        public string Category { get; set; } = "Otros";
    }
}
