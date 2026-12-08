using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;
using System.Linq;

namespace ArcangelPos.Services
{
    public class PreSaleService
    {
        private readonly DatabaseConnection _db;

        public PreSaleService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<PreSale>> GetPreSalesAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT ps.*, c.nombres as ClientName, c.documento as ClientDocument
                FROM pre_sales ps
                LEFT JOIN clients c ON ps.id_cliente = c.id
                WHERE ps.id_store = @StoreId
                ORDER BY ps.created_at DESC";
            return await connection.QueryAsync<PreSale>(sql, new { StoreId = storeId });
        }

        public async Task<IEnumerable<PreSalesProduct>> GetPreSaleDetailsAsync(ulong saleId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT psp.*, p.name as ProductName
                FROM pre_sales_products psp
                JOIN products p ON psp.id_product = p.id
                WHERE psp.id_sale = @SaleId";
            return await connection.QueryAsync<PreSalesProduct>(sql, new { SaleId = saleId });
        }

        public async Task<ulong> SavePreSaleAsync(PreSale sale, List<PreSalesProduct> products)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            try { await connection.ExecuteAsync("ALTER TABLE pre_sales ADD COLUMN table_number INT NULL"); } catch { }
            using var transaction = connection.BeginTransaction();

            try
            {
                string sqlSale = @"
                    INSERT INTO pre_sales (id_cliente, table_number, precio_total, descuento, id_pago, id_usuario, id_store, created_at, updated_at) 
                    VALUES (@IdCliente, @TableNumber, @PrecioTotal, @Descuento, @IdPago, @IdUsuario, @IdStore, NOW(), NOW());
                    SELECT LAST_INSERT_ID();";
                
                ulong saleId = await connection.ExecuteScalarAsync<ulong>(sqlSale, sale, transaction);

                foreach (var p in products)
                {
                    p.IdSale = saleId;
                    string sqlProd = "INSERT INTO pre_sales_products (id_sale, id_product, cantidad, precio, created_at, updated_at) VALUES (@IdSale, @IdProduct, @Cantidad, @Precio, NOW(), NOW())";
                    await connection.ExecuteAsync(sqlProd, p, transaction);
                }

                transaction.Commit();

                // Notificación por correo del apartado (fire-and-forget)
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        decimal total = decimal.TryParse(sale.PrecioTotal, out var t) ? t : 0;
                        await EmailService.SendApartadoEmailAsync((long)saleId, total);
                    }
                    catch (Exception ex) { LoggerService.LogError("[Email] Error enviando notificación de apartado", ex); }
                });

                return saleId;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public async Task<PreSale?> GetPreSaleByTableAsync(int tableNumber, int storeId)
        {
            using var connection = _db.CreateConnection();
            try { await connection.ExecuteAsync("ALTER TABLE pre_sales ADD COLUMN table_number INT NULL"); } catch { }
            return await connection.QueryFirstOrDefaultAsync<PreSale>(
                "SELECT * FROM pre_sales WHERE table_number = @TableNumber AND id_store = @StoreId ORDER BY id DESC LIMIT 1",
                new { TableNumber = tableNumber, StoreId = storeId });
        }

        public async Task<bool> UpdatePreSaleAsync(ulong saleId, PreSale sale, List<PreSalesProduct> products)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                await connection.ExecuteAsync(
                    @"UPDATE pre_sales SET precio_total = @PrecioTotal, descuento = @Descuento, updated_at = NOW() WHERE id = @Id",
                    new { sale.PrecioTotal, sale.Descuento, Id = saleId }, transaction);

                await connection.ExecuteAsync("DELETE FROM pre_sales_products WHERE id_sale = @Id", new { Id = saleId }, transaction);

                string sqlProd = "INSERT INTO pre_sales_products (id_sale, id_product, cantidad, precio, created_at, updated_at) VALUES (@IdSale, @IdProduct, @Cantidad, @Precio, NOW(), NOW())";
                foreach (var p in products)
                {
                    p.IdSale = saleId;
                    await connection.ExecuteAsync(sqlProd, p, transaction);
                }

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public async Task<bool> DeletePreSaleAsync(ulong saleId)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            try { await connection.ExecuteAsync("ALTER TABLE pre_sales ADD COLUMN table_number INT NULL"); } catch { }
            using var transaction = connection.BeginTransaction();
            try
            {
                await connection.ExecuteAsync("DELETE FROM pre_sales_products WHERE id_sale = @id", new { id = saleId }, transaction);
                int rows = await connection.ExecuteAsync("DELETE FROM pre_sales WHERE id = @id", new { id = saleId }, transaction);
                transaction.Commit();
                return rows > 0;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        /// <summary>
        /// Elimina las pre-ventas de días anteriores (no completadas) y sus productos.
        /// Mantiene las del día actual. Retorna la cantidad eliminada.
        /// </summary>
        public async Task<int> DeleteOldPreSalesAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            try { await connection.ExecuteAsync("ALTER TABLE pre_sales ADD COLUMN table_number INT NULL"); } catch { }
            using var transaction = connection.BeginTransaction();
            try
            {
                var old = await connection.QueryAsync<ulong>(
                    "SELECT id FROM pre_sales WHERE id_store = @StoreId AND created_at < CURDATE()",
                    new { StoreId = storeId }, transaction);

                var ids = old.ToList();
                if (ids.Count == 0)
                {
                    transaction.Commit();
                    return 0;
                }

                foreach (var id in ids)
                {
                    await connection.ExecuteAsync("DELETE FROM pre_sales_products WHERE id_sale = @id", new { id }, transaction);
                    await connection.ExecuteAsync("DELETE FROM pre_sales WHERE id = @id", new { id }, transaction);
                }

                transaction.Commit();
                return ids.Count;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }
}
