using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;
using MySqlConnector;

namespace ArcangelPos.Services
{
    public class ReturnService
    {
        private readonly DatabaseConnection _db;

        public ReturnService()
        {
            _db = new DatabaseConnection();
            EnsureTableExists();
        }
        
        private void EnsureTableExists()
        {
            using (var conn = _db.CreateConnection())
            {
                // Devoluciones table just for audit
                var createSql = @"
                    CREATE TABLE IF NOT EXISTS returns (
                        id INT AUTO_INCREMENT PRIMARY KEY,
                        id_sale INT NOT NULL,
                        total_returned DECIMAL(10,2) NOT NULL,
                        user_id INT DEFAULT 1,
                        return_date DATETIME DEFAULT CURRENT_TIMESTAMP
                    )";
                conn.Execute(createSql);
            }
        }

        public async Task<IEnumerable<Sale>> GetTodaySalesAsync()
        {
            using (var connection = _db.CreateConnection())
            {
                const string sql = @"
                    SELECT sales.id as Id, sales.id_cliente as IdCliente, sales.precio_total as PrecioTotal, 
                           sales.created_at as CreatedAt
                    FROM sales
                    WHERE DATE(sales.created_at) = CURDATE()
                    ORDER BY sales.created_at DESC";
                return await connection.QueryAsync<Sale>(sql);
            }
        }

        public async Task<bool> ProcessReturnAsync(ulong saleId)
        {
            // Use MySqlConnection directly to access BeginTransactionAsync
            using (var connection = (MySqlConnection)_db.CreateConnection())
            {
                await connection.OpenAsync();
                using (var trans = await connection.BeginTransactionAsync())
                {
                    try
                    {
                        // 1. Get Sale info & full details for email notification before deleting
                        var saleInfo = await connection.QueryFirstOrDefaultAsync<dynamic>(@"
                            SELECT s.id as Id, 
                                   s.created_at as CreatedAt,
                                   CAST(REPLACE(IFNULL(s.precio_total, '0'), ',', '.') AS DECIMAL(10,2)) as PrecioTotal,
                                   CAST(REPLACE(IFNULL(s.descuento, '0'), ',', '.') AS DECIMAL(10,2)) as Descuento,
                                   IFNULL(c.nombres, 'Público General') as ClientName,
                                   IFNULL(v.nombre, 'N/A') as SellerName
                            FROM sales s
                            LEFT JOIN clients c ON s.id_cliente = c.id
                            LEFT JOIN vendedores v ON s.id_vendedor = v.id
                            WHERE s.id = @saleId", new { saleId }, transaction: trans);

                        if (saleInfo == null)
                        {
                            LoggerService.LogError($"ProcessReturn: No se encontró la venta {saleId}");
                            return false;
                        }

                        decimal totalReturnedVal = Convert.ToDecimal(saleInfo.PrecioTotal);
                        LoggerService.LogInfo($"[Return] Anulando venta {saleId} por ${totalReturnedVal}");

                        var returnProducts = (await connection.QueryAsync<ReturnProductItem>(@"
                            SELECT pr.name as ProductName, sp.cantidad as Cantidad, CAST(REPLACE(IFNULL(sp.precio, '0'), ',', '.') AS DECIMAL(10,2)) as Precio
                            FROM sales_products sp
                            JOIN products pr ON sp.id_product = pr.id
                            WHERE sp.id_sale = @saleId", new { saleId }, transaction: trans))?.ToList() ?? new List<ReturnProductItem>();

                        var returnPayments = (await connection.QueryAsync<ReturnPaymentItem>(@"
                            SELECT mp.nombre as MeanName, ap.amount as Amount
                            FROM payments p
                            JOIN amount_payments ap ON ap.id_payment = p.id
                            JOIN means_of_payment mp ON mp.id = ap.id_mean_payment
                            WHERE p.id_sale = @saleId", new { saleId }, transaction: trans))?.ToList() ?? new List<ReturnPaymentItem>();

                        var returnEmailModel = new ReturnDetailEmailModel
                        {
                            SaleId = (long)saleId,
                            TotalReturned = totalReturnedVal,
                            Descuento = Convert.ToDecimal(saleInfo.Descuento),
                            ClientName = (string)saleInfo.ClientName,
                            SellerName = (string)saleInfo.SellerName,
                            SaleDate = (DateTime)saleInfo.CreatedAt,
                            Products = returnProducts,
                            Payments = returnPayments
                        };

                        // 2. Return Inventory for each product sold
                        var products = await connection.QueryAsync<dynamic>(
                            "SELECT id_product, cantidad FROM sales_products WHERE id_sale = @saleId",
                            new { saleId }, transaction: trans);

                        int productCount = 0;
                        foreach (var prod in products)
                        {
                            productCount++;
                            await connection.ExecuteAsync(
                                "UPDATE products SET quantity = quantity + @qty WHERE id = @id",
                                new { qty = (int)prod.cantidad, id = Convert.ToInt64(prod.id_product) },
                                transaction: trans);
                        }
                        LoggerService.LogInfo($"[Return] Reintegrados {productCount} producto(s) al inventario");

                        // 3. Delete dependencies (amount_payments, payments, sales_products, sale)
                        var paymentRows = await connection.QueryAsync<dynamic>(
                            "SELECT id FROM payments WHERE id_sale = @saleId",
                            new { saleId }, transaction: trans);

                        foreach (var paymentRow in paymentRows)
                        {
                            long pid = Convert.ToInt64(paymentRow.id);
                            await connection.ExecuteAsync(
                                "DELETE FROM amount_payments WHERE id_payment = @pid",
                                new { pid }, transaction: trans);
                            await connection.ExecuteAsync(
                                "DELETE FROM payments WHERE id = @pid",
                                new { pid }, transaction: trans);
                        }

                        // Delete discounts if any
                        await connection.ExecuteAsync(
                            "DELETE FROM discounts WHERE id_sale = @saleId",
                            new { saleId }, transaction: trans);

                        await connection.ExecuteAsync(
                            "DELETE FROM sales_products WHERE id_sale = @saleId",
                            new { saleId }, transaction: trans);
                        await connection.ExecuteAsync(
                            "DELETE FROM sales WHERE id = @saleId",
                            new { saleId }, transaction: trans);

                        // 4. Audit record
                        await connection.ExecuteAsync(
                            "INSERT INTO returns (id_sale, total_returned, return_date) VALUES (@SaleId, @TotalRecord, NOW())",
                            new { SaleId = (long)saleId, TotalRecord = totalReturnedVal },
                            transaction: trans);

                        await trans.CommitAsync();
                        LoggerService.LogInfo($"[Return] Venta {saleId} anulada correctamente.");

                        // Notificación por correo de la devolución (fire-and-forget)
                        _ = System.Threading.Tasks.Task.Run(async () =>
                        {
                            try
                            {
                                await EmailService.SendReturnEmailAsync(returnEmailModel);
                            }
                            catch (Exception ex) { LoggerService.LogError("[Email] Error enviando notificación de devolución", ex); }
                        });

                        return true;
                    }
                    catch (Exception ex)
                    {
                        await trans.RollbackAsync();
                        LoggerService.LogError($"Error procesando devolución para Venta {saleId}", ex);
                        throw;
                    }
                }
            }
        }
    }
}
