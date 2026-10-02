using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Dapper;
using ArcangelPos.Data;
using System.Linq;
using ArcangelPos.Models;

namespace ArcangelPos.Services
{
    public class ReportService
    {
        private readonly DatabaseConnection _db;

        public ReportService()
        {
            _db = new DatabaseConnection();
        }

        public async Task<DailyReportModel> GetDailyReportAsync(DateTime date, int storeId)
        {
            try
            {
                using var connection = _db.CreateConnection();
                string dateStr = date.ToString("yyyy-MM-dd");
                LoggerService.LogInfo($"[Report] Cargando reporte para fecha: {dateStr} (Original: {date})");

                // 1. Total Ventas Contado (Payments linked to sales)
                string sqlVentas = @"
                    SELECT IFNULL(SUM(ap.amount), 0)
                    FROM amount_payments ap
                    JOIN payments p ON ap.id_payment = p.id
                    WHERE p.id_sale IS NOT NULL 
                    AND DATE(ap.created_at) = @DateStr";
                decimal totalVentas = await connection.QueryFirstOrDefaultAsync<decimal>(sqlVentas, new { DateStr = dateStr });
                LoggerService.LogInfo($"[Report] Total Ventas Contado: {totalVentas}");

                // 2. Total Apartados (Payments linked to reservations)
                string sqlApartados = @"
                    SELECT IFNULL(SUM(ap.amount), 0)
                    FROM amount_payments ap
                    JOIN payments p ON ap.id_payment = p.id
                    WHERE p.id_reservation IS NOT NULL 
                    AND DATE(ap.created_at) = @DateStr";
                decimal totalApartados = await connection.QueryFirstOrDefaultAsync<decimal>(sqlApartados, new { DateStr = dateStr });
                LoggerService.LogInfo($"[Report] Total Apartados: {totalApartados}");

                // 3. Payment summaries (Total per mean of payment)
                string sqlPayments = @"
                    SELECT 
                        m.nombre as PaymentName,
                        IFNULL(SUM(ap.amount), 0) as Total
                    FROM amount_payments ap
                    JOIN means_of_payment m ON ap.id_mean_payment = m.id
                    WHERE DATE(ap.created_at) = @DateStr
                    GROUP BY m.nombre";
                var results = await connection.QueryAsync<PaymentSummary>(sqlPayments, new { DateStr = dateStr });
                var summaryList = results?.ToList() ?? new List<PaymentSummary>();
                LoggerService.LogInfo($"[Report] Resúmenes de pago encontrados: {summaryList.Count}");

                // 4. Sale ID range
                string sqlSaleRange = @"
                    SELECT MIN(id) as MinId, MAX(id) as MaxId
                    FROM sales
                    WHERE DATE(created_at) = @DateStr";
                var saleRange = await connection.QueryFirstOrDefaultAsync<dynamic>(sqlSaleRange, new { DateStr = dateStr });

                // 5. Opening cash (caja apertura)
                string sqlCaja = @"
                    SELECT initial FROM caja
                    WHERE fecha = @DateStr OR DATE(created_at) = @DateStr
                    ORDER BY id DESC LIMIT 1";
                decimal apertura = 0;
                try { apertura = await connection.QueryFirstOrDefaultAsync<decimal>(sqlCaja, new { DateStr = dateStr }); } catch { }
                LoggerService.LogInfo($"[Report] Monto Apertura: {apertura}");

                // Map dynamic range
                int minId = 0;
                int maxId = 0;
                if (saleRange != null)
                {
                    var dict = (IDictionary<string, object>)saleRange;
                    if (dict.ContainsKey("MinId") && dict["MinId"] != null) minId = Convert.ToInt32(dict["MinId"]);
                    if (dict.ContainsKey("MaxId") && dict["MaxId"] != null) maxId = Convert.ToInt32(dict["MaxId"]);
                }
                LoggerService.LogInfo($"[Report] Rango de Ventas: {minId} - {maxId}");

                // 6. Vouchers for the day
                string sqlVouchers = @"
                    SELECT proveedor, descripcion, valor, status
                    FROM vouchers
                    WHERE DATE(created_at) = @DateStr
                    ORDER BY id";
                var vouchers = (await connection.QueryAsync<VoucherSummary>(sqlVouchers, new { DateStr = dateStr }))?.ToList() ?? new List<VoucherSummary>();

                // 7. Sale details (products, payment method, discount)
                string sqlSaleDetails = @"
                    SELECT 
                        s.id as SaleId,
                        CAST(REPLACE(IFNULL(s.precio_total, '0'), ',', '.') AS DECIMAL(10,2)) as PrecioTotal,
                        CAST(REPLACE(IFNULL(s.descuento, '0'), ',', '.') AS DECIMAL(10,2)) as Descuento,
                        s.created_at as CreatedAt,
                        c.nombres as ClientName,
                        GROUP_CONCAT(CONCAT(pr.name, ' x', sp.cantidad) SEPARATOR ', ') as Products,
                        IFNULL(
                            (SELECT mp.nombre FROM payments p2 
                             JOIN amount_payments ap2 ON ap2.id_payment = p2.id 
                             JOIN means_of_payment mp ON mp.id = ap2.id_mean_payment
                             WHERE p2.id_sale = s.id LIMIT 1), 
                            'N/A') as PaymentMethod
                    FROM sales s
                    LEFT JOIN clients c ON s.id_cliente = c.id
                    JOIN sales_products sp ON sp.id_sale = s.id
                    LEFT JOIN products pr ON pr.id = sp.id_product
                    WHERE DATE(s.created_at) = @DateStr
                    GROUP BY s.id, s.precio_total, s.descuento, s.created_at, c.nombres
                    ORDER BY s.created_at";
                var saleDetails = (await connection.QueryAsync<SaleDetailSummary>(sqlSaleDetails, new { DateStr = dateStr }))?.ToList() ?? new List<SaleDetailSummary>();
                LoggerService.LogInfo($"[Report] Detalle de ventas encontradas: {saleDetails.Count}");

                // 8. Returns for the day
                string sqlReturns = @"
                    SELECT 
                        id as ReturnId,
                        id_sale as SaleId,
                        total_returned as TotalReturned,
                        return_date as ReturnDate
                    FROM returns
                    WHERE DATE(return_date) = @DateStr
                    ORDER BY return_date";
                var returnDetails = (await connection.QueryAsync<ReturnDetailSummary>(sqlReturns, new { DateStr = dateStr }))?.ToList() ?? new List<ReturnDetailSummary>();
                LoggerService.LogInfo($"[Report] Devoluciones encontradas: {returnDetails.Count}");

                return new DailyReportModel
                {
                    Date = date,
                    TotalSales = totalVentas,
                    TotalApartados = totalApartados,
                    Summaries = summaryList,
                    MontoApertura = apertura,
                    VentaIdDesde = minId,
                    VentaIdHasta = maxId,
                    Vouchers = vouchers,
                    SaleDetails = saleDetails,
                    ReturnDetails = returnDetails,
                    GeneratedBy = AuthService.CurrentUser?.Name ?? "Sistema"
                };
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al cargar reporte diario", ex);
                return new DailyReportModel { Date = date, Summaries = new List<PaymentSummary>(), TotalSales = 0, Vouchers = new List<VoucherSummary>() };
            }
        }

        public async Task<IEnumerable<CommissionRecord>> GetCommissionReportAsync(DateTime from, DateTime to, CommissionSetting setting)
        {
            var dateFrom = from.Date;
            var dateTo = to.Date.AddDays(1).AddTicks(-1);

            using var connection = _db.CreateConnection();
            
            var sqlSales = @"
                SELECT s.id as SaleId, s.id_vendedor as VendedorId, v.nombre as VendedorNombre, 
                       CAST(s.precio_total AS DECIMAL(10,2)) as PrecioTotal,
                       (SELECT SUM(cantidad) FROM sales_products sp WHERE sp.id_sale = s.id) as CantidadProductos, s.created_at as fecha
                FROM sales s
                JOIN vendedores v ON s.id_vendedor = v.id
                WHERE s.created_at BETWEEN @dateFrom AND @dateTo";
            
            var sales = await connection.QueryAsync<dynamic>(sqlSales, new { dateFrom, dateTo });
            
            var records = new List<CommissionRecord>();
            var grouped = sales.GroupBy(s => new { 
                Id = (int)s.VendedorId, 
                Nombre = (string)s.VendedorNombre,
                Fecha = ((DateTime)s.fecha).Date
            }).ToList();

            foreach (var group in grouped)
            {
                var record = new CommissionRecord
                {
                    VendedorId = group.Key.Id,
                    VendedorNombre = group.Key.Nombre,
                    Fecha = group.Key.Fecha,
                    CantidadVentas = group.Count(),
                    TotalVendido = group.Sum(s => (decimal)s.PrecioTotal)
                };

                decimal comisionTotal = 0;
                string regla = "";

                if (setting != null)
                {
                    if (setting.Tipo == "POR_VENTA")
                    {
                        var validSales = group.Where(s => (decimal)s.PrecioTotal >= setting.MinimoValor).ToList();
                        if (validSales.Count >= setting.MinimoCantidad)
                        {
                            if (setting.EsPorcentaje)
                            {
                                comisionTotal = validSales.Sum(s => (decimal)s.PrecioTotal) * (setting.ValorComision / 100);
                                regla = $"{setting.ValorComision}% ventas > ${setting.MinimoValor:N0}";
                            }
                            else
                            {
                                comisionTotal = validSales.Count * setting.ValorComision;
                                regla = $"${setting.ValorComision:N0} x venta > ${setting.MinimoValor:N0}";
                            }
                        }
                        else { regla = $"No superó min {setting.MinimoCantidad} ventas"; }
                    }
                    else // POR_PRODUCTO
                    {
                        long totalProducts = group.Sum(s => (long)(s.CantidadProductos ?? 0));
                        if (totalProducts >= setting.MinimoCantidad)
                        {
                            if (setting.EsPorcentaje)
                            {
                                comisionTotal = record.TotalVendido * (setting.ValorComision / 100);
                                regla = $"{setting.ValorComision}% total por {totalProducts} prods";
                            }
                            else
                            {
                                comisionTotal = totalProducts * setting.ValorComision;
                                regla = $"${setting.ValorComision:N0} x {totalProducts} prods";
                            }
                        }
                        else { regla = $"No superó min {setting.MinimoCantidad} prods"; }
                    }
                }
                else
                {
                    regla = "Sin configuración global";
                }

                record.ComisionCalculada = comisionTotal;
                record.ReglaAplicada = regla;
                records.Add(record);
            }
            return records;
        }
    }

    public class DailyReportModel
    {
        public DateTime Date { get; set; }
        public decimal TotalSales { get; set; }
        public decimal TotalApartados { get; set; }
        public decimal MontoApertura { get; set; }
        public int VentaIdDesde { get; set; }
        public int VentaIdHasta { get; set; }
        public string GeneratedBy { get; set; }
        public List<PaymentSummary> Summaries { get; set; }
        public List<VoucherSummary> Vouchers { get; set; } = new List<VoucherSummary>();
        public List<SaleDetailSummary> SaleDetails { get; set; } = new List<SaleDetailSummary>();
        public List<ReturnDetailSummary> ReturnDetails { get; set; } = new List<ReturnDetailSummary>();
    }

    public class PaymentSummary
    {
        public string PaymentName { get; set; }
        public decimal Total { get; set; }
    }

    public class VoucherSummary
    {
        public string Proveedor { get; set; }
        public string Descripcion { get; set; }
        public decimal Valor { get; set; }
        public string Status { get; set; }
    }

    public class SaleDetailSummary
    {
        public int SaleId { get; set; }
        public decimal PrecioTotal { get; set; }
        public decimal Descuento { get; set; }
        public string Products { get; set; }
        public string PaymentMethod { get; set; }
        public string ClientName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ReturnDetailSummary
    {
        public int ReturnId { get; set; }
        public int SaleId { get; set; }
        public decimal TotalReturned { get; set; }
        public DateTime ReturnDate { get; set; }
    }
}
