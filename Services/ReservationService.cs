using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using ArcangelPos.Models;
using System.Data;

namespace ArcangelPos.Services
{
    public class ReservationService
    {
        private readonly DatabaseConnection _db;

        public ReservationService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<IEnumerable<Reservation>> GetActiveReservationsAsync(int storeId)
        {
            using var connection = _db.CreateConnection();
            // JOIN con clients para traer nombre y teléfono
            string sql = @"
                SELECT 
                    r.id, r.date_vencimiento as DateVencimiento, r.id_cliente, r.precio_total as PrecioTotal, 
                    r.descuento, r.id_pago, r.id_usuario, r.id_store, r.observacion, r.created_at as CreatedAt,
                    c.nombres as ClientName, c.telefono as ClientPhone
                FROM reservations r
                JOIN clients c ON r.id_cliente = c.id
                WHERE r.id_store = @StoreId
                ORDER BY r.created_at DESC";
            
            return await connection.QueryAsync<Reservation>(sql, new { StoreId = storeId });
        }

        public async Task<IEnumerable<ReservedProduct>> GetReservationDetailsAsync(ulong reservationId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT rp.*, p.name as ProductName
                FROM reserved_products rp
                JOIN products p ON rp.id_product = p.id
                WHERE rp.id_reservation = @ResId";
            return await connection.QueryAsync<ReservedProduct>(sql, new { ResId = reservationId });
        }

        public async Task<IEnumerable<PaymentAllocation>> GetReservationPaymentsAsync(ulong reservationId)
        {
            using var connection = _db.CreateConnection();
            string sql = @"
                SELECT mp.id as MeanPaymentId, mp.nombre as MeanPaymentName, ap.amount as Amount
                FROM payments p
                JOIN amount_payments ap ON ap.id_payment = p.id
                JOIN means_of_payment mp ON mp.id = ap.id_mean_payment
                WHERE p.id_reservation = @ResId";
            return await connection.QueryAsync<PaymentAllocation>(sql, new { ResId = reservationId });
        }

        public async Task<ulong> CreateReservationAsync(Reservation res, List<ReservedProduct> products, List<PaymentAllocation> payments)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                string sqlRes = @"
                    INSERT INTO reservations (id_cliente, precio_total, descuento, id_pago, id_usuario, id_store, observacion, date_vencimiento, created_at, updated_at) 
                    VALUES (@IdCliente, @PrecioTotal, @Descuento, @IdPago, @IdUsuario, @IdStore, @Observacion, @DateVencimiento, @CreatedAt, @UpdatedAt);
                    SELECT LAST_INSERT_ID();";
                
                var now = DateTime.Now;
                var resParams = new {
                    res.IdCliente, res.PrecioTotal, res.Descuento, res.IdPago, res.IdUsuario, res.IdStore, res.Observacion, res.DateVencimiento,
                    CreatedAt = now, UpdatedAt = now
                };
                
                ulong resId = await connection.ExecuteScalarAsync<ulong>(sqlRes, resParams, transaction);

                foreach (var p in products)
                {
                    // Validar Stock si no se permite negativo
                    if (!ConfigService.Current.AllowNegativeStock)
                    {
                        string checkStockSql = "SELECT quantity FROM products WHERE id = @IdProduct";
                        int currentStock = await connection.QueryFirstOrDefaultAsync<int>(checkStockSql, new { IdProduct = p.IdProduct }, transaction);
                        if (currentStock < p.Cantidad)
                        {
                            throw new Exception($"Stock insuficiente para reservar el producto. Stock disponible: {currentStock}");
                        }
                    }

                    p.IdReservation = (int)resId;
                    string sqlProd = "INSERT INTO reserved_products (id_reservation, id_product, cantidad, precio, created_at, updated_at) VALUES (@IdReservation, @IdProduct, @Cantidad, @Precio, @CreatedAt, @UpdatedAt)";
                    await connection.ExecuteAsync(sqlProd, new { p.IdReservation, p.IdProduct, p.Cantidad, p.Precio, CreatedAt = now, UpdatedAt = now }, transaction);

                    // Restar del Stock
                    string stockSql = @"UPDATE products SET quantity = quantity - @Cantidad, updated_at = @UpdatedAt WHERE id = @IdProduct";
                    await connection.ExecuteAsync(stockSql, new { Cantidad = p.Cantidad, IdProduct = p.IdProduct, UpdatedAt = now }, transaction);
                }

                if (payments != null && payments.Any())
                {
                    string paymentSql = "INSERT INTO payments (id_reservation, created_at, updated_at) VALUES (@ResId, @CreatedAt, @UpdatedAt); SELECT LAST_INSERT_ID();";
                    var paymentId = await connection.ExecuteScalarAsync<ulong>(paymentSql, new { ResId = resId, CreatedAt = now, UpdatedAt = now }, transaction);

                    foreach (var p in payments)
                    {
                        string amountPaySql = @"INSERT INTO amount_payments (id_payment, id_mean_payment, amount, id_store, created_at, updated_at) 
                                                VALUES (@PaymentId, @MeanId, @Amount, @StoreId, @CreatedAt, @UpdatedAt)";
                        await connection.ExecuteAsync(amountPaySql, new { PaymentId = paymentId, MeanId = p.MeanPaymentId, Amount = p.Amount, StoreId = res.IdStore, CreatedAt = now, UpdatedAt = now }, transaction);
                    }

                    // Vincular el id_pago en la tabla reservations
                    string updateResSql = "UPDATE reservations SET id_pago = @PaymentId WHERE id = @ResId";
                    await connection.ExecuteAsync(updateResSql, new { PaymentId = paymentId, ResId = resId }, transaction);
                }

                transaction.Commit();
                return resId;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public async Task<bool> UpdateReservationAsync(Reservation res, List<ReservedProduct> products, List<PaymentAllocation> payments)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();

            try
            {
                // 1. Update reservation record
                string sqlUpdate = @"
                    UPDATE reservations 
                    SET precio_total = @PrecioTotal, observacion = @Observacion, date_vencimiento = @DateVencimiento, updated_at = NOW() 
                    WHERE id = @Id";
                await connection.ExecuteAsync(sqlUpdate, res, transaction);

                // 2. Refresh products (delete and re-insert)
                // First, return previous stock
                var oldProducts = await connection.QueryAsync<ReservedProduct>("SELECT * FROM reserved_products WHERE id_reservation = @Id", new { Id = res.Id }, transaction);
                foreach (var oldP in oldProducts)
                {
                    await connection.ExecuteAsync("UPDATE products SET quantity = quantity + @Cantidad WHERE id = @IdProduct", new { Cantidad = oldP.Cantidad, IdProduct = oldP.IdProduct }, transaction);
                }

                await connection.ExecuteAsync("DELETE FROM reserved_products WHERE id_reservation = @Id", new { Id = res.Id }, transaction);
                
                foreach (var p in products)
                {
                    // Validar Stock si no se permite negativo
                    if (!ConfigService.Current.AllowNegativeStock)
                    {
                        string checkStockSql = "SELECT quantity FROM products WHERE id = @IdProduct";
                        int currentStock = await connection.QueryFirstOrDefaultAsync<int>(checkStockSql, new { IdProduct = p.IdProduct }, transaction);
                        if (currentStock < p.Cantidad)
                        {
                            throw new Exception($"Stock insuficiente para reservar el producto. Stock disponible: {currentStock}");
                        }
                    }

                    p.IdReservation = (int)res.Id;
                    string sqlProd = "INSERT INTO reserved_products (id_reservation, id_product, cantidad, precio, created_at, updated_at) VALUES (@IdReservation, @IdProduct, @Cantidad, @Precio, NOW(), NOW())";
                    await connection.ExecuteAsync(sqlProd, p, transaction);

                    // Restar del Stock
                    await connection.ExecuteAsync("UPDATE products SET quantity = quantity - @Cantidad WHERE id = @IdProduct", new { Cantidad = p.Cantidad, IdProduct = p.IdProduct }, transaction);
                }

                // 3. Add ONLY new payments
                var newPayments = payments?.Where(p => p.IsNew).ToList();
                if (newPayments != null && newPayments.Any())
                {
                    // Check if there's already a 'payments' record for this reservation
                    var paymentId = await connection.ExecuteScalarAsync<ulong?>("SELECT id FROM payments WHERE id_reservation = @ResId LIMIT 1", new { ResId = res.Id }, transaction);
                    
                    if (paymentId == null)
                    {
                        string paymentSql = "INSERT INTO payments (id_reservation, created_at, updated_at) VALUES (@ResId, NOW(), NOW()); SELECT LAST_INSERT_ID();";
                        paymentId = await connection.ExecuteScalarAsync<ulong>(paymentSql, new { ResId = res.Id }, transaction);
                    }

                    foreach (var p in newPayments)
                    {
                        string amountPaySql = @"INSERT INTO amount_payments (id_payment, id_mean_payment, amount, id_store, created_at, updated_at) 
                                                VALUES (@PaymentId, @MeanId, @Amount, @StoreId, NOW(), NOW())";
                        await connection.ExecuteAsync(amountPaySql, new { PaymentId = paymentId.Value, MeanId = p.MeanPaymentId, Amount = p.Amount.ToString(), StoreId = res.IdStore }, transaction);
                    }
                }

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> CompleteReservationAsync(ulong reservationId, ulong saleId)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                // Transferir pagos a la venta
                string sqlPayments = "UPDATE payments SET id_reservation = NULL, id_sale = @SaleId WHERE id_reservation = @ResId";
                await connection.ExecuteAsync(sqlPayments, new { SaleId = saleId, ResId = reservationId }, transaction);

                // También actualizar id_pago en la tabla sales
                string sqlUpdateSale = "UPDATE sales SET id_pago = (SELECT id FROM payments WHERE id_sale = @SaleId LIMIT 1) WHERE id = @SaleId";
                await connection.ExecuteAsync(sqlUpdateSale, new { SaleId = saleId }, transaction);

                await connection.ExecuteAsync("DELETE FROM reserved_products WHERE id_reservation = @Id", new { Id = reservationId }, transaction);
                await connection.ExecuteAsync("DELETE FROM reservations WHERE id = @Id", new { Id = reservationId }, transaction);
                
                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                return false;
            }
        }

        public async Task<bool> UpdateReservationVencimientoAsync(ulong reservationId, DateTime newVencimiento)
        {
            using var connection = _db.CreateConnection();
            string sql = "UPDATE reservations SET date_vencimiento = @NewVenc, updated_at = NOW() WHERE id = @Id";
            int affected = await connection.ExecuteAsync(sql, new { NewVenc = newVencimiento, Id = reservationId });
            return affected > 0;
        }

        public async Task<bool> CancelReservationAsync(ulong reservationId)
        {
            using var connection = _db.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();
            try
            {
                // 1. Return stock
                var products = await connection.QueryAsync<ReservedProduct>("SELECT * FROM reserved_products WHERE id_reservation = @Id", new { Id = reservationId }, transaction);
                foreach (var p in products)
                {
                    await connection.ExecuteAsync("UPDATE products SET quantity = quantity + @Cantidad WHERE id = @IdProduct", new { Cantidad = p.Cantidad, IdProduct = p.IdProduct }, transaction);
                }

                // 2. Delete reservation (Payments remain in DB but disconnected or we can nullify the FK)
                // The payments table has id_reservation. If we delete the reservation, we should nullify the FK to keep history.
                await connection.ExecuteAsync("UPDATE payments SET id_reservation = NULL WHERE id_reservation = @Id", new { Id = reservationId }, transaction);
                
                await connection.ExecuteAsync("DELETE FROM reserved_products WHERE id_reservation = @Id", new { Id = reservationId }, transaction);
                await connection.ExecuteAsync("DELETE FROM reservations WHERE id = @Id", new { Id = reservationId }, transaction);

                transaction.Commit();
                return true;
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al cancelar apartado", ex);
                transaction.Rollback();
                return false;
            }
        }
    }
}
