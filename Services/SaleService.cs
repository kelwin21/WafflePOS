using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;
using System.Data;

namespace ArcangelPos.Services
{
    public class SaleService
    {
        private readonly DatabaseConnection _db;

        public SaleService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<ulong> ProcessSaleAsync(Sale sale, decimal discountAmount, decimal discountPercent, List<PaymentAllocation> payments)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // 1. Insertar la venta
                string saleSql = @"INSERT INTO sales (id_cliente, precio_total, descuento, observaciones, id_pago, id_usuario, id_vendedor, id_store, created_at, updated_at) 
                                   VALUES (@IdCliente, @PrecioTotal, @Descuento, @Observaciones, @IdPago, @IdUsuario, @IdVendedor, @IdStore, @CreatedAt, @UpdatedAt);
                                   SELECT LAST_INSERT_ID();";
                
                var now = DateTime.Now;
                var saleParams = new {
                    sale.IdCliente, sale.PrecioTotal, sale.Descuento, sale.Observaciones, sale.IdPago, sale.IdUsuario, sale.IdVendedor, sale.IdStore,
                    CreatedAt = now, UpdatedAt = now
                };

                var saleId = await connection.ExecuteScalarAsync<ulong>(saleSql, saleParams, transaction);

                // 2. Insertar productos de la venta
                foreach (var product in sale.Products)
                {
                    // Validar Stock si no se permite negativo
                    if (!ConfigService.Current.AllowNegativeStock)
                    {
                        string checkStockSql = "SELECT quantity FROM products WHERE id = @IdProduct";
                        int currentStock = await connection.QueryFirstOrDefaultAsync<int>(checkStockSql, new { IdProduct = product.IdProduct }, transaction);
                        if (currentStock < product.Cantidad)
                        {
                            throw new Exception($"Stock insuficiente para el producto {product.ProductName ?? product.IdProduct.ToString()}. Stock disponible: {currentStock}");
                        }
                    }

                    product.IdSale = (int)saleId;
                    string prodSql = @"INSERT INTO sales_products (id_sale, cantidad, id_product, precio, created_at, updated_at) 
                                       VALUES (@IdSale, @Cantidad, @IdProduct, @Precio, @CreatedAt, @UpdatedAt)";
                    await connection.ExecuteAsync(prodSql, new { product.IdSale, product.Cantidad, product.IdProduct, product.Precio, CreatedAt = now, UpdatedAt = now }, transaction);

                    // Stock infinito: no se reduce el stock al vender
                    // string stockSql = @"UPDATE products SET quantity = quantity - @Cantidad, updated_at = @UpdatedAt WHERE id = @IdProduct";
                    // await connection.ExecuteAsync(stockSql, new { Cantidad = product.Cantidad, IdProduct = product.IdProduct, UpdatedAt = now }, transaction);
                }

                // 3. Insertar Descuento si existe
                if (discountAmount > 0)
                {
                    string discSql = @"INSERT INTO discounts (id_sale, amount, percent, created_at, updated_at) 
                                       VALUES (@SaleId, @Amount, @Percent, @CreatedAt, @UpdatedAt)";
                    await connection.ExecuteAsync(discSql, new { SaleId = saleId, Amount = discountAmount, Percent = discountPercent, CreatedAt = now, UpdatedAt = now }, transaction);
                }

                // 4. Insertar Pagos
                string paymentSql = "INSERT INTO payments (id_sale, created_at, updated_at) VALUES (@SaleId, @CreatedAt, @UpdatedAt); SELECT LAST_INSERT_ID();";
                var paymentId = await connection.ExecuteScalarAsync<ulong>(paymentSql, new { SaleId = saleId, CreatedAt = now, UpdatedAt = now }, transaction);
                foreach (var p in payments.Where(pay => pay.IsNew))
                {
                    string amountPaySql = @"INSERT INTO amount_payments (id_payment, id_mean_payment, amount, id_store, created_at, updated_at) 
                                            VALUES (@PaymentId, @MeanId, @Amount, @StoreId, @CreatedAt, @UpdatedAt)";
                    await connection.ExecuteAsync(amountPaySql, new { PaymentId = paymentId, MeanId = p.MeanPaymentId, Amount = p.Amount, StoreId = sale.IdStore, CreatedAt = now, UpdatedAt = now }, transaction);

                    if (!string.IsNullOrWhiteSpace(p.BonoCode))
                    {
                        const string useBonoSql = @"
                            UPDATE bonos 
                            SET status = 'USADO', id_sale_used = @SaleId, updated_at = @Now 
                            WHERE codigo = @BonoCode AND status = 'ACTIVO'";
                        await connection.ExecuteAsync(useBonoSql, new { SaleId = saleId, Now = now, BonoCode = p.BonoCode.Trim().ToUpper() }, transaction);
                    }
                }

                // 5. Vincular el id_pago en la tabla sales
                string updateSaleSql = "UPDATE sales SET id_pago = @PaymentId WHERE id = @SaleId";
                await connection.ExecuteAsync(updateSaleSql, new { PaymentId = paymentId, SaleId = saleId }, transaction);

                transaction.Commit();

                // Notificación por correo de la venta (fire-and-forget)
                _ = System.Threading.Tasks.Task.Run(async () =>
                {
                    try
                    {
                        decimal total = decimal.TryParse(sale.PrecioTotal, out var t) ? t : 0;
                        await EmailService.SendSaleEmailAsync((long)saleId, total);
                    }
                    catch (Exception ex) { LoggerService.LogError("[Email] Error enviando notificación de venta", ex); }
                });

                return saleId;
            }
            catch (Exception)
            {
                transaction.Rollback();
                throw;
            }
        }
        public async Task<IEnumerable<SaleProduct>> GetSaleProducts(ulong saleId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT sp.*, p.name as ProductName 
                FROM sales_products sp
                JOIN products p ON sp.id_product = p.id
                WHERE sp.id_sale = @saleId";
            return await connection.QueryAsync<SaleProduct>(sql, new { saleId });
        }

        public async Task<IEnumerable<PaymentAllocation>> GetSalePaymentsAsync(ulong saleId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT mp.id as MeanPaymentId, mp.nombre as MeanPaymentName, ap.amount as Amount
                FROM payments p
                JOIN amount_payments ap ON ap.id_payment = p.id
                JOIN means_of_payment mp ON mp.id = ap.id_mean_payment
                WHERE p.id_sale = @SaleId";
            return await connection.QueryAsync<PaymentAllocation>(sql, new { SaleId = saleId });
        }

        public async Task<IEnumerable<Sale>> GetSalesByDate(DateTime from, DateTime to)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT s.*, c.nombres as ClientName 
                FROM sales s
                LEFT JOIN clients c ON s.id_cliente = c.id
                WHERE s.created_at BETWEEN @from AND @to 
                ORDER BY s.created_at DESC";
            return await connection.QueryAsync<Sale>(sql, new { from = from.Date, to = to.Date.AddDays(1).AddSeconds(-1) });
        }
    }
}
