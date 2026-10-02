using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using ArcangelPos.Data;
using ArcangelPos.Models;
using Dapper;

namespace ArcangelPos.Services
{
    public static class EmailService
    {
        private static DateTime? _lastSentPreviousDayReportDate = null;
        private static readonly object _previousDayLock = new object();
        private static bool _isPreviousDaySending = false;

        /// <summary>
        /// Sends the daily report/corte Z for a given date.
        /// </summary>
        public static async Task SendDailyReportAsync(DailyReportModel report, DateTime date)
        {
            if (!ConfigService.Current.EmailEnabled) return;
            if (string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo)) return;

            string subject = $"Cierre de Caja — {ConfigService.Current.BusinessName} — {date:dd/MM/yyyy}";
            string body = BuildEmailHtml(report, date);

            await SendEmailAsync(subject, body);
        }

        /// <summary>
        /// Sends the daily report of the PREVIOUS day. Called on cash opening or DB connection retry.
        /// Reintenta automáticamente cada 30 segundos hasta que el correo se envíe correctamente.
        /// Solo se envía una vez por día.
        /// </summary>
        public static async Task SendPreviousDayReportAsync()
        {
            if (!ConfigService.Current.EmailEnabled) return;
            if (string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo)) return;

            lock (_previousDayLock)
            {
                if (_lastSentPreviousDayReportDate.HasValue && _lastSentPreviousDayReportDate.Value.Date == DateTime.Today)
                {
                    LoggerService.LogInfo($"[Email] El correo del cierre del día anterior ya fue enviado el día de hoy ({DateTime.Today:dd/MM/yyyy}).");
                    return;
                }
                if (_isPreviousDaySending) return;
                _isPreviousDaySending = true;
            }

            DateTime yesterday = DateTime.Today.AddDays(-1);
            int attempt = 0;
            try
            {
                while (true)
                {
                    attempt++;
                    try
                    {
                        var reportService = new ReportService();
                        var report = await reportService.GetDailyReportAsync(yesterday, 1);

                        string subject = $"Resumen del Día Anterior — {ConfigService.Current.BusinessName} — {yesterday:dd/MM/yyyy}";
                        string body = BuildEmailHtml(report, yesterday);
                        await SendEmailAsync(subject, body);

                        lock (_previousDayLock) { _lastSentPreviousDayReportDate = DateTime.Today; }
                        LoggerService.LogInfo($"[Email] Correo del día anterior enviado (intento {attempt}).");
                        return;
                    }
                    catch (Exception ex)
                    {
                        LoggerService.LogError($"[Email] Intento {attempt} fallido enviando correo del día anterior. Reintentando en 30s...", ex);
                        await Task.Delay(TimeSpan.FromSeconds(30));
                    }
                }
            }
            finally
            {
                lock (_previousDayLock) { _isPreviousDaySending = false; }
            }
        }

        /// <summary>
        /// Sends a test email to verify SMTP configuration.
        /// </summary>
        public static async Task SendTestEmailAsync()
        {
            string subject = $"Prueba de configuración — {ConfigService.Current.BusinessName}";
            string body = $@"
<html><body style='font-family: Arial, sans-serif; padding: 20px;'>
  <h2 style='color: #4CAF50;'>✅ Configuración de Email Correcta</h2>
  <p>Este es un correo de prueba de <strong>{ConfigService.Current.BusinessName}</strong>.</p>
  <p>El sistema está listo para enviar notificaciones de cierre de caja.</p>
  <hr/>
  <small style='color:#888;'>ArcangelPos — {DateTime.Now:dd/MM/yyyy HH:mm}</small>
</body></html>";

            await SendEmailAsync(subject, body);
        }

        // -----------------------------------------------------------------------
        // Notificaciones por operación (venta / apartado / vale / devolución)
        // Se envían al mismo destinatario del corte Z (ConfigService.Current.EmailTo).
        // -----------------------------------------------------------------------

        public static async Task SendSaleEmailAsync(long saleId, decimal fallbackTotal = 0)
        {
            if (!ShouldNotify(ConfigService.Current.EmailOnSale)) return;

            try
            {
                using var connection = new DatabaseConnection().CreateConnection();

                string sqlSale = @"
                    SELECT 
                        s.id as SaleId,
                        CAST(REPLACE(IFNULL(s.precio_total, '0'), ',', '.') AS DECIMAL(10,2)) as PrecioTotal,
                        CAST(REPLACE(IFNULL(s.descuento, '0'), ',', '.') AS DECIMAL(10,2)) as Descuento,
                        s.observaciones as Observaciones,
                        s.created_at as CreatedAt,
                        IFNULL(c.nombres, 'Público General') as ClientName,
                        IFNULL(v.nombre, 'N/A') as SellerName,
                        IFNULL(u.name, 'Sistema') as UserName
                    FROM sales s
                    LEFT JOIN clients c ON s.id_cliente = c.id
                    LEFT JOIN vendedores v ON s.id_vendedor = v.id
                    LEFT JOIN users u ON s.id_usuario = u.id
                    WHERE s.id = @SaleId";

                var saleInfo = await connection.QueryFirstOrDefaultAsync<dynamic>(sqlSale, new { SaleId = saleId });

                string sqlProducts = @"
                    SELECT 
                        pr.name as ProductName,
                        sp.cantidad as Cantidad,
                        CAST(REPLACE(IFNULL(sp.precio, '0'), ',', '.') AS DECIMAL(10,2)) as Precio
                    FROM sales_products sp
                    JOIN products pr ON sp.id_product = pr.id
                    WHERE sp.id_sale = @SaleId";

                var products = (await connection.QueryAsync<dynamic>(sqlProducts, new { SaleId = saleId }))?.ToList();

                string sqlPayments = @"
                    SELECT 
                        mp.nombre as MeanName,
                        ap.amount as Amount
                    FROM payments p
                    JOIN amount_payments ap ON ap.id_payment = p.id
                    JOIN means_of_payment mp ON mp.id = ap.id_mean_payment
                    WHERE p.id_sale = @SaleId";

                var payments = (await connection.QueryAsync<dynamic>(sqlPayments, new { SaleId = saleId }))?.ToList();

                string subject = $"🧾 Venta #{saleId} registrada — {ConfigService.Current.BusinessName} — {DateTime.Now:dd/MM/yyyy HH:mm}";
                string htmlBody = BuildDetailedSaleHtml(saleId, saleInfo, products, payments, fallbackTotal);

                await SendEmailAsync(subject, htmlBody);
            }
            catch (Exception ex)
            {
                LoggerService.LogError($"[Email] Error enviando correo detallado de venta #{saleId}", ex);
            }
        }

        public static async Task SendApartadoEmailAsync(long apartadoId, decimal fallbackTotal = 0)
        {
            if (!ShouldNotify(ConfigService.Current.EmailOnApartado)) return;

            try
            {
                using var connection = new DatabaseConnection().CreateConnection();

                string sqlPreSale = @"
                    SELECT 
                        ps.id as Id,
                        CAST(REPLACE(IFNULL(ps.precio_total, '0'), ',', '.') AS DECIMAL(10,2)) as PrecioTotal,
                        CAST(REPLACE(IFNULL(ps.descuento, '0'), ',', '.') AS DECIMAL(10,2)) as Descuento,
                        ps.created_at as CreatedAt,
                        IFNULL(c.nombres, 'Público General') as ClientName,
                        IFNULL(u.name, 'Sistema') as UserName
                    FROM pre_sales ps
                    LEFT JOIN clients c ON ps.id_cliente = c.id
                    LEFT JOIN users u ON ps.id_usuario = u.id
                    WHERE ps.id = @Id";

                var info = await connection.QueryFirstOrDefaultAsync<dynamic>(sqlPreSale, new { Id = apartadoId });
                List<dynamic>? products = null;

                if (info != null)
                {
                    string sqlProds = @"
                        SELECT 
                            pr.name as ProductName,
                            psp.cantidad as Cantidad,
                            CAST(REPLACE(IFNULL(psp.precio, '0'), ',', '.') AS DECIMAL(10,2)) as Precio
                        FROM pre_sales_products psp
                        JOIN products pr ON psp.id_product = pr.id
                        WHERE psp.id_sale = @Id";
                    products = (await connection.QueryAsync<dynamic>(sqlProds, new { Id = apartadoId }))?.ToList();
                }
                else
                {
                    string sqlRes = @"
                        SELECT 
                            r.id as Id,
                            CAST(REPLACE(IFNULL(r.precio_total, '0'), ',', '.') AS DECIMAL(10,2)) as PrecioTotal,
                            CAST(REPLACE(IFNULL(r.descuento, '0'), ',', '.') AS DECIMAL(10,2)) as Descuento,
                            r.observacion as Observaciones,
                            r.date_vencimiento as DateVencimiento,
                            r.created_at as CreatedAt,
                            IFNULL(c.nombres, 'Público General') as ClientName,
                            IFNULL(u.name, 'Sistema') as UserName
                        FROM reservations r
                        LEFT JOIN clients c ON r.id_cliente = c.id
                        LEFT JOIN users u ON r.id_usuario = u.id
                        WHERE r.id = @Id";

                    info = await connection.QueryFirstOrDefaultAsync<dynamic>(sqlRes, new { Id = apartadoId });

                    if (info != null)
                    {
                        string sqlResProds = @"
                            SELECT 
                                pr.name as ProductName,
                                rp.cantidad as Cantidad,
                                CAST(REPLACE(IFNULL(rp.precio, '0'), ',', '.') AS DECIMAL(10,2)) as Precio
                            FROM reserved_products rp
                            JOIN products pr ON rp.id_product = pr.id
                            WHERE rp.id_reservation = @Id";
                        products = (await connection.QueryAsync<dynamic>(sqlResProds, new { Id = apartadoId }))?.ToList();
                    }
                }

                string subject = $"📦 Apartado #{apartadoId} registrado — {ConfigService.Current.BusinessName} — {DateTime.Now:dd/MM/yyyy HH:mm}";
                string htmlBody = BuildDetailedApartadoHtml(apartadoId, info, products, fallbackTotal);

                await SendEmailAsync(subject, htmlBody);
            }
            catch (Exception ex)
            {
                LoggerService.LogError($"[Email] Error enviando correo detallado de apartado #{apartadoId}", ex);
            }
        }

        public static async Task SendValeEmailAsync(Voucher v)
        {
            if (!ShouldNotify(ConfigService.Current.EmailOnVale)) return;
            try
            {
                string subject = $"🎫 Vale #{(v.Id > 0 ? v.Id.ToString() : "NUEVO")} registrado — {ConfigService.Current.BusinessName} — {DateTime.Now:dd/MM/yyyy HH:mm}";
                string htmlBody = BuildDetailedValeHtml(v);
                await SendEmailAsync(subject, htmlBody);
            }
            catch (Exception ex)
            {
                LoggerService.LogError($"[Email] Error enviando correo de vale", ex);
            }
        }

        public static async Task SendValeEmailAsync(string descripcion, decimal valor)
        {
            await SendValeEmailAsync(new Voucher { Descripcion = descripcion, Valor = valor, Proveedor = "N/A", Status = "ACTIVO", CreatedAt = DateTime.Now });
        }

        public static async Task SendReturnEmailAsync(ReturnDetailEmailModel model)
        {
            if (!ShouldNotify(ConfigService.Current.EmailOnReturn)) return;
            try
            {
                string subject = $"↩️ Devolución Venta #{model.SaleId} — {ConfigService.Current.BusinessName} — {DateTime.Now:dd/MM/yyyy HH:mm}";
                string htmlBody = BuildDetailedReturnHtml(model);
                await SendEmailAsync(subject, htmlBody);
            }
            catch (Exception ex)
            {
                LoggerService.LogError($"[Email] Error enviando correo detallado de devolución #{model.SaleId}", ex);
            }
        }

        public static async Task SendReturnEmailAsync(long saleId, decimal total)
        {
            await SendReturnEmailAsync(new ReturnDetailEmailModel { SaleId = saleId, TotalReturned = total });
        }

        private static bool ShouldNotify(bool flag)
        {
            if (!flag) return false;
            if (!ConfigService.Current.EmailEnabled) return false;
            if (string.IsNullOrWhiteSpace(ConfigService.Current.EmailTo)) return false;
            return true;
        }

        private static string BuildDetailedSaleHtml(long saleId, dynamic? saleInfo, List<dynamic>? products, List<dynamic>? payments, decimal fallbackTotal)
        {
            string businessName = ConfigService.Current.BusinessName;
            decimal total = saleInfo != null ? Convert.ToDecimal(saleInfo.PrecioTotal) : fallbackTotal;
            decimal descuento = saleInfo != null ? Convert.ToDecimal(saleInfo.Descuento) : 0;
            string clientName = saleInfo != null ? Convert.ToString(saleInfo.ClientName) : "Público General";
            string sellerName = saleInfo != null ? Convert.ToString(saleInfo.SellerName) : "N/A";
            string userName = saleInfo != null ? Convert.ToString(saleInfo.UserName) : "Sistema";
            string observaciones = saleInfo != null ? Convert.ToString(saleInfo.Observaciones) : "";
            DateTime date = saleInfo != null ? (DateTime)saleInfo.CreatedAt : DateTime.Now;

            var sb = new StringBuilder();
            sb.Append($@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 25px; max-width: 580px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #3f51b5; padding-bottom: 15px; margin-bottom: 20px; }}
    .header h1 {{ margin: 0; color: #3f51b5; font-size: 22px; }}
    .header p {{ margin: 4px 0 0; color: #777; font-size: 13px; }}
    .info-box {{ background: #f8f9ff; border: 1px solid #e0e6ff; border-radius: 8px; padding: 12px 16px; margin-bottom: 18px; font-size: 14px; }}
    .info-box table {{ width: 100%; border-collapse: collapse; }}
    .info-box td {{ padding: 3px 0; }}
    .section-title {{ font-weight: bold; font-size: 13px; text-transform: uppercase; color: #3f51b5; margin: 18px 0 8px; letter-spacing: 0.5px; }}
    table.data-table {{ width: 100%; border-collapse: collapse; margin-bottom: 16px; font-size: 14px; }}
    table.data-table th {{ background: #3f51b5; color: white; padding: 8px 10px; text-align: left; }}
    table.data-table td {{ padding: 8px 10px; border-bottom: 1px solid #eee; }}
    table.data-table tr:nth-child(even) {{ background: #fcfcfc; }}
    .total-box {{ background: #3f51b5; color: white; border-radius: 8px; padding: 14px 18px; font-size: 16px; font-weight: bold; margin-bottom: 16px; display: flex; justify-content: space-between; align-items: center; }}
    .footer {{ text-align: center; margin-top: 22px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 14px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>🏪 {businessName}</h1>
    <p>Comprobante de Venta #{saleId} — {date:dd/MM/yyyy HH:mm}</p>
  </div>

  <div class='info-box'>
    <table>
      <tr><td style='color:#666;'>Venta #:</td><td style='font-weight:bold;'>#{saleId}</td></tr>
      <tr><td style='color:#666;'>Cliente:</td><td style='font-weight:bold; color:#3f51b5;'>{clientName}</td></tr>
      <tr><td style='color:#666;'>Vendedor:</td><td>{sellerName} (Registrado por: {userName})</td></tr>
      <tr><td style='color:#666;'>Fecha:</td><td>{date:dd/MM/yyyy HH:mm}</td></tr>
    </table>
  </div>");

            if (products != null && products.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>🛒 Productos de la Venta</div>
  <table class='data-table'>
    <thead>
      <tr>
        <th>Producto</th>
        <th style='text-align:center;'>Cant.</th>
        <th style='text-align:right;'>Precio Unit.</th>
        <th style='text-align:right;'>Subtotal</th>
      </tr>
    </thead>
    <tbody>");
                foreach (var p in products)
                {
                    int cant = Convert.ToInt32(p.Cantidad);
                    decimal precio = Convert.ToDecimal(p.Precio);
                    decimal sub = cant * precio;
                    sb.Append($@"
      <tr>
        <td>{p.ProductName}</td>
        <td style='text-align:center;'>{cant}</td>
        <td style='text-align:right;'>$ {precio:N0}</td>
        <td style='text-align:right; font-weight:bold;'>$ {sub:N0}</td>
      </tr>");
                }
                sb.Append("    </tbody>\n  </table>");
            }

            if (descuento > 0)
            {
                sb.Append($@"
  <div style='text-align:right; font-size:14px; color:#d32f2f; margin-bottom:8px;'>
    <strong>Descuento Aplicado:</strong> -$ {descuento:N0}
  </div>");
            }

            sb.Append($@"
  <div class='total-box'>
    <span>TOTAL VENTA:</span>
    <span style='font-size:20px;'>$ {total:N0}</span>
  </div>");

            if (payments != null && payments.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>💳 Desglose de Pago</div>
  <table class='data-table'>
    <tbody>");
                foreach (var pay in payments)
                {
                    decimal amt = Convert.ToDecimal(pay.Amount);
                    sb.Append($@"
      <tr>
        <td>{pay.MeanName}</td>
        <td style='text-align:right; font-weight:bold;'>$ {amt:N0}</td>
      </tr>");
                }
                sb.Append("    </tbody>\n  </table>");
            }

            if (!string.IsNullOrWhiteSpace(observaciones))
            {
                sb.Append($@"
  <div style='background:#fff9c4; border-radius:6px; padding:10px; font-size:13px; margin-bottom:14px;'>
    <strong>Observaciones:</strong> {observaciones}
  </div>");
            }

            sb.Append(@"
  <div class='footer'>ArcangelPos — Sistema de Punto de Venta</div>
</div>
</body>
</html>");

            return sb.ToString();
        }

        private static string BuildDetailedApartadoHtml(long apartadoId, dynamic? info, List<dynamic>? products, decimal fallbackTotal)
        {
            string businessName = ConfigService.Current.BusinessName;
            decimal total = info != null ? Convert.ToDecimal(info.PrecioTotal) : fallbackTotal;
            decimal descuento = info != null ? Convert.ToDecimal(info.Descuento) : 0;
            string clientName = info != null ? Convert.ToString(info.ClientName) : "Público General";
            string userName = info != null ? Convert.ToString(info.UserName) : "Sistema";
            DateTime date = info != null ? (DateTime)info.CreatedAt : DateTime.Now;

            var sb = new StringBuilder();
            sb.Append($@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 25px; max-width: 580px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #ff9800; padding-bottom: 15px; margin-bottom: 20px; }}
    .header h1 {{ margin: 0; color: #e65100; font-size: 22px; }}
    .header p {{ margin: 4px 0 0; color: #777; font-size: 13px; }}
    .info-box {{ background: #fff8e1; border: 1px solid #ffe0b2; border-radius: 8px; padding: 12px 16px; margin-bottom: 18px; font-size: 14px; }}
    .info-box table {{ width: 100%; border-collapse: collapse; }}
    .info-box td {{ padding: 3px 0; }}
    .section-title {{ font-weight: bold; font-size: 13px; text-transform: uppercase; color: #e65100; margin: 18px 0 8px; letter-spacing: 0.5px; }}
    table.data-table {{ width: 100%; border-collapse: collapse; margin-bottom: 16px; font-size: 14px; }}
    table.data-table th {{ background: #ef6c00; color: white; padding: 8px 10px; text-align: left; }}
    table.data-table td {{ padding: 8px 10px; border-bottom: 1px solid #eee; }}
    .total-box {{ background: #ef6c00; color: white; border-radius: 8px; padding: 14px 18px; font-size: 16px; font-weight: bold; margin-bottom: 16px; display: flex; justify-content: space-between; align-items: center; }}
    .footer {{ text-align: center; margin-top: 22px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 14px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>📦 {businessName}</h1>
    <p>Comprobante de Apartado #{apartadoId} — {date:dd/MM/yyyy HH:mm}</p>
  </div>

  <div class='info-box'>
    <table>
      <tr><td style='color:#666;'>Apartado #:</td><td style='font-weight:bold;'>#{apartadoId}</td></tr>
      <tr><td style='color:#666;'>Cliente:</td><td style='font-weight:bold; color:#e65100;'>{clientName}</td></tr>
      <tr><td style='color:#666;'>Registrado por:</td><td>{userName}</td></tr>
      <tr><td style='color:#666;'>Fecha:</td><td>{date:dd/MM/yyyy HH:mm}</td></tr>
    </table>
  </div>");

            if (products != null && products.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>📦 Productos Apartados</div>
  <table class='data-table'>
    <thead>
      <tr>
        <th>Producto</th>
        <th style='text-align:center;'>Cant.</th>
        <th style='text-align:right;'>Precio Unit.</th>
        <th style='text-align:right;'>Subtotal</th>
      </tr>
    </thead>
    <tbody>");
                foreach (var p in products)
                {
                    int cant = Convert.ToInt32(p.Cantidad);
                    decimal precio = Convert.ToDecimal(p.Precio);
                    decimal sub = cant * precio;
                    sb.Append($@"
      <tr>
        <td>{p.ProductName}</td>
        <td style='text-align:center;'>{cant}</td>
        <td style='text-align:right;'>$ {precio:N0}</td>
        <td style='text-align:right; font-weight:bold;'>$ {sub:N0}</td>
      </tr>");
                }
                sb.Append("    </tbody>\n  </table>");
            }

            if (descuento > 0)
            {
                sb.Append($@"
  <div style='text-align:right; font-size:14px; color:#d32f2f; margin-bottom:8px;'>
    <strong>Descuento:</strong> -$ {descuento:N0}
  </div>");
            }

            sb.Append($@"
  <div class='total-box'>
    <span>TOTAL APARTADO:</span>
    <span style='font-size:20px;'>$ {total:N0}</span>
  </div>

  <div class='footer'>ArcangelPos — Sistema de Punto de Venta</div>
</div>
</body>
</html>");

            return sb.ToString();
        }

        private static string BuildDetailedValeHtml(Voucher v)
        {
            string businessName = ConfigService.Current.BusinessName;
            return $@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 25px; max-width: 540px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #2e7d32; padding-bottom: 15px; margin-bottom: 20px; }}
    .header h1 {{ margin: 0; color: #2e7d32; font-size: 22px; }}
    .header p {{ margin: 4px 0 0; color: #777; font-size: 13px; }}
    .info-box {{ background: #e8f5e9; border: 1px solid #c8e6c9; border-radius: 8px; padding: 16px; margin-bottom: 18px; font-size: 14px; }}
    .info-box table {{ width: 100%; border-collapse: collapse; }}
    .info-box td {{ padding: 5px 0; }}
    .footer {{ text-align: center; margin-top: 22px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 14px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>🎫 {businessName}</h1>
    <p>Comprobante de Vale registrado — {DateTime.Now:dd/MM/yyyy HH:mm}</p>
  </div>

  <div class='info-box'>
    <table>
      <tr><td style='color:#555;'>Referencia #:</td><td style='font-weight:bold;'>#{(v.Id > 0 ? v.Id.ToString() : "NUEVO")}</td></tr>
      <tr><td style='color:#555;'>Proveedor / Destinatario:</td><td style='font-weight:bold; color:#2e7d32;'>{v.Proveedor}</td></tr>
      <tr><td style='color:#555;'>Concepto / Descripción:</td><td>{v.Descripcion}</td></tr>
      <tr><td style='color:#555;'>Estado:</td><td><span style='background:#c8e6c9; color:#1b5e20; padding:2px 8px; border-radius:4px; font-weight:bold;'>{v.Status ?? "ACTIVO"}</span></td></tr>
      <tr><td style='color:#555;'>Fecha de Registro:</td><td>{v.CreatedAt:dd/MM/yyyy HH:mm}</td></tr>
    </table>
  </div>

  <div style='background:#2e7d32; color:white; border-radius:8px; padding:14px 18px; font-size:16px; font-weight:bold; display:flex; justify-content:space-between; align-items:center;'>
    <span>VALOR DEL VALE:</span>
    <span style='font-size:22px;'>$ {v.Valor:N0}</span>
  </div>

  <div class='footer'>ArcangelPos — Sistema de Punto de Venta</div>
</div>
</body>
</html>";
        }

        private static string BuildDetailedReturnHtml(ReturnDetailEmailModel m)
        {
            string businessName = ConfigService.Current.BusinessName;
            var sb = new StringBuilder();
            sb.Append($@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 25px; max-width: 580px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #d32f2f; padding-bottom: 15px; margin-bottom: 20px; }}
    .header h1 {{ margin: 0; color: #d32f2f; font-size: 22px; }}
    .header p {{ margin: 4px 0 0; color: #777; font-size: 13px; }}
    .info-box {{ background: #ffebee; border: 1px solid #ffcdd2; border-radius: 8px; padding: 12px 16px; margin-bottom: 18px; font-size: 14px; }}
    .info-box table {{ width: 100%; border-collapse: collapse; }}
    .info-box td {{ padding: 3px 0; }}
    .section-title {{ font-weight: bold; font-size: 13px; text-transform: uppercase; color: #d32f2f; margin: 18px 0 8px; letter-spacing: 0.5px; }}
    table.data-table {{ width: 100%; border-collapse: collapse; margin-bottom: 16px; font-size: 14px; }}
    table.data-table th {{ background: #d32f2f; color: white; padding: 8px 10px; text-align: left; }}
    table.data-table td {{ padding: 8px 10px; border-bottom: 1px solid #eee; }}
    .total-box {{ background: #d32f2f; color: white; border-radius: 8px; padding: 14px 18px; font-size: 16px; font-weight: bold; margin-bottom: 16px; display: flex; justify-content: space-between; align-items: center; }}
    .footer {{ text-align: center; margin-top: 22px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 14px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>↩️ {businessName}</h1>
    <p>Notificación de Devolución / Anulación — {DateTime.Now:dd/MM/yyyy HH:mm}</p>
  </div>

  <div class='info-box'>
    <table>
      <tr><td style='color:#666;'>Venta Anulada #:</td><td style='font-weight:bold; color:#d32f2f;'>#{m.SaleId}</td></tr>
      <tr><td style='color:#666;'>Cliente:</td><td style='font-weight:bold;'>{m.ClientName}</td></tr>
      <tr><td style='color:#666;'>Vendedor Original:</td><td>{m.SellerName}</td></tr>
      <tr><td style='color:#666;'>Fecha de Venta Original:</td><td>{m.SaleDate:dd/MM/yyyy HH:mm}</td></tr>
      <tr><td style='color:#666;'>Fecha de Anulación:</td><td>{DateTime.Now:dd/MM/yyyy HH:mm}</td></tr>
    </table>
  </div>");

            if (m.Products != null && m.Products.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>🔄 Productos Reintegrados al Inventario</div>
  <table class='data-table'>
    <thead>
      <tr>
        <th>Producto</th>
        <th style='text-align:center;'>Cant.</th>
        <th style='text-align:right;'>Precio Unit.</th>
        <th style='text-align:right;'>Subtotal</th>
      </tr>
    </thead>
    <tbody>");
                foreach (var p in m.Products)
                {
                    sb.Append($@"
      <tr>
        <td>{p.ProductName}</td>
        <td style='text-align:center;'>{p.Cantidad}</td>
        <td style='text-align:right;'>$ {p.Precio:N0}</td>
        <td style='text-align:right; font-weight:bold;'>$ {p.Subtotal:N0}</td>
      </tr>");
                }
                sb.Append("    </tbody>\n  </table>");
            }

            if (m.Descuento > 0)
            {
                sb.Append($@"
  <div style='text-align:right; font-size:14px; color:#d32f2f; margin-bottom:8px;'>
    <strong>Descuento que tenía la venta:</strong> -$ {m.Descuento:N0}
  </div>");
            }

            sb.Append($@"
  <div class='total-box'>
    <span>TOTAL ANULADO / DEVUELTO:</span>
    <span style='font-size:20px;'>$ {m.TotalReturned:N0}</span>
  </div>");

            if (m.Payments != null && m.Payments.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>💳 Medios de Pago Reembolsados</div>
  <table class='data-table'>
    <tbody>");
                foreach (var pay in m.Payments)
                {
                    sb.Append($@"
      <tr>
        <td>{pay.MeanName}</td>
        <td style='text-align:right; font-weight:bold;'>$ {pay.Amount:N0}</td>
      </tr>");
                }
                sb.Append("    </tbody>\n  </table>");
            }

            sb.Append(@"
  <div class='footer'>ArcangelPos — Sistema de Punto de Venta</div>
</div>
</body>
</html>");

            return sb.ToString();
        }

        private static string BuildOperationHtml(string titulo, string detalle, long id)
        {
            string businessName = ConfigService.Current.BusinessName;
            return $@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 30px; max-width: 520px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #3f51b5; padding-bottom: 18px; margin-bottom: 20px; }}
    .header h1 {{ margin: 0; color: #3f51b5; font-size: 22px; }}
    .header p {{ margin: 5px 0 0; color: #888; font-size: 13px; }}
    .detalle {{ font-size: 16px; text-align: center; padding: 20px; background: #f0f3ff; border-radius: 8px; }}
    .footer {{ text-align: center; margin-top: 22px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 14px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>🏪 {businessName}</h1>
    <p>Notificación de operación — {DateTime.Now:dddd, dd 'de' MMMM 'de' yyyy HH:mm}</p>
  </div>
  <div class='detalle'>
    <div style='font-size:13px; text-transform:uppercase; letter-spacing:1px; color:#3f51b5; margin-bottom:8px;'>{titulo}</div>
    {(id > 0 ? $"<div style='color:#777; font-size:13px; margin-bottom:6px;'>Referencia: #{id}</div>" : "")}
    <div>{detalle}</div>
  </div>
  <div class='footer'>ArcangelPos — Sistema de Punto de Venta</div>
</div>
</body>
</html>";
        }

        // -----------------------------------------------------------------------
        // Private helpers
        // -----------------------------------------------------------------------

        private static async Task SendEmailAsync(string subject, string htmlBody)
        {
            var cfg = ConfigService.Current;

            using var client = new SmtpClient(cfg.SmtpHost, cfg.SmtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(cfg.EmailFrom, SecureStore.Unprotect(cfg.EmailPassword)),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 15000
            };

            using var message = new MailMessage
            {
                From = new MailAddress(cfg.EmailFrom, cfg.BusinessName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(cfg.EmailTo);

            await client.SendMailAsync(message);
            LoggerService.LogInfo($"[Email] Correo enviado a {cfg.EmailTo} — Asunto: {subject}");
        }

        private static string BuildEmailHtml(DailyReportModel report, DateTime date)
        {
            var sb = new StringBuilder();
            string businessName = ConfigService.Current.BusinessName;
            decimal totalVouchers = report.Vouchers?.Sum(v => v.Valor) ?? 0;
            decimal efectivoBruto = report.Summaries?
                .FirstOrDefault(s => s.PaymentName.ToLower().Contains("efectivo"))?.Total ?? 0;
            decimal efectivoNeto = efectivoBruto - totalVouchers;
            decimal totalGeneral = report.TotalSales + report.TotalApartados;

            sb.Append($@"
<!DOCTYPE html>
<html>
<head>
  <meta charset='utf-8'/>
  <style>
    body {{ font-family: 'Segoe UI', Arial, sans-serif; background: #f4f4f4; margin: 0; padding: 20px; color: #333; }}
    .card {{ background: #fff; border-radius: 10px; padding: 30px; max-width: 600px; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,0.08); }}
    .header {{ text-align: center; border-bottom: 3px solid #3f51b5; padding-bottom: 20px; margin-bottom: 25px; }}
    .header h1 {{ margin: 0; color: #3f51b5; font-size: 24px; }}
    .header p {{ margin: 5px 0 0; color: #888; font-size: 14px; }}
    .section-title {{ font-weight: bold; font-size: 13px; text-transform: uppercase; color: #3f51b5; margin: 20px 0 8px; letter-spacing: 1px; }}
    table {{ width: 100%; border-collapse: collapse; margin-bottom: 15px; }}
    td {{ padding: 8px 12px; }}
    td:last-child {{ text-align: right; font-weight: bold; }}
    tr:nth-child(even) {{ background: #f8f9ff; }}
    .total-row {{ background: #3f51b5 !important; color: white; font-size: 16px; }}
    .total-row td {{ color: white; }}
    .highlight {{ font-size: 22px; font-weight: bold; color: #3f51b5; text-align: center; padding: 15px; background: #f0f3ff; border-radius: 8px; margin: 10px 0; }}
    .footer {{ text-align: center; margin-top: 25px; color: #aaa; font-size: 12px; border-top: 1px solid #eee; padding-top: 15px; }}
    .badge {{ display: inline-block; background: #e8f5e9; color: #388e3c; border-radius: 4px; padding: 2px 8px; font-size: 12px; }}
  </style>
</head>
<body>
<div class='card'>
  <div class='header'>
    <h1>🏪 {businessName}</h1>
    <p>Cierre de Caja — {date:dddd, dd 'de' MMMM 'de' yyyy}</p>
    <p>Generado por: {report.GeneratedBy ?? "Sistema"}</p>
  </div>

  <div class='section-title'>📊 Resumen General</div>
  <table>
<tr><td>💰 Monto de Apertura</td><td>$ {report.MontoApertura:N0}</td></tr>
    <tr><td>🛒 Total Ventas Contado</td><td>$ {report.TotalSales:N0}</td></tr>
    <tr><td>📦 Total Apartados</td><td>$ {report.TotalApartados:N0}</td></tr>
    <tr class='total-row'><td>✅ TOTAL DEL DÍA</td><td>$ {totalGeneral:N0}</td></tr>
  </table>

  <div class='highlight'>Total del Día: $ {totalGeneral:N0}</div>
");

            if (report.VentaIdDesde > 0)
            {
                sb.Append($@"
  <div class='section-title'>🔢 Rango de Ventas</div>
  <table>
    <tr><td>Venta Inicial</td><td>#{report.VentaIdDesde}</td></tr>
    <tr><td>Venta Final</td><td>#{report.VentaIdHasta}</td></tr>
  </table>
");
            }

            if (report.Summaries != null && report.Summaries.Count > 0)
            {
                sb.Append(@"
  <div class='section-title'>💳 Desglose por Medio de Pago</div>
  <table>");
                foreach (var s in report.Summaries)
                {
                    sb.Append($"<tr><td>{s.PaymentName}</td><td>$ {s.Total:N0}</td></tr>");
                }
                sb.Append("</table>");
            }

            if (report.Vouchers != null && report.Vouchers.Count > 0)
            {
                sb.Append($@"
  <div class='section-title'>🎫 Vales del Día</div>
  <table>");
                foreach (var v in report.Vouchers)
                {
                    string statusBadge = v.Status?.ToUpper() == "ANULADO" 
                        ? "<span style='color:#d32f2f;font-size:11px;'> (ANULADO)</span>" 
                        : "";
                    sb.Append($"<tr><td>{v.Proveedor} — {v.Descripcion}{statusBadge}</td><td>$ {v.Valor:N0}</td></tr>");
                }
                sb.Append($"<tr><td><strong>Total Vales</strong></td><td><strong>$ {totalVouchers:N0}</strong></td></tr>");
                sb.Append("</table>");

                sb.Append($@"
  <div class='section-title'>💵 Efectivo Real</div>
  <table>
    <tr><td>Efectivo Bruto</td><td>$ {efectivoBruto:N0}</td></tr>
    <tr><td>(-) Vales</td><td>$ {totalVouchers:N0}</td></tr>
    <tr class='total-row'><td>Efectivo Neto</td><td>$ {efectivoNeto:N0}</td></tr>
  </table>
");
            }

            // ---- DETALLE DE VENTAS ----
            if (report.SaleDetails != null && report.SaleDetails.Count > 0)
            {
                sb.Append($@"
  <div class='section-title'>🧾 Detalle de Ventas ({report.SaleDetails.Count})</div>
");
                foreach (var sale in report.SaleDetails)
                {
                    string discountInfo = sale.Descuento > 0 ? $" — Descuento: $ {sale.Descuento:N0}" : "";
                    string clientInfo = !string.IsNullOrWhiteSpace(sale.ClientName) ? sale.ClientName : "Público General";
                    sb.Append($@"
  <div style='border:1px solid #e0e0e0; border-radius:6px; padding:10px 14px; margin-bottom:10px; background:#fafbff;'>
    <div style='font-weight:bold; color:#3f51b5; font-size:14px; margin-bottom:6px;'>
      Venta #{sale.SaleId} — {sale.CreatedAt:HH:mm}
    </div>
    <table style='margin-bottom:0;'>
      <tr><td style='padding:3px 8px;'>Cliente</td><td style='padding:3px 8px;'>{clientInfo}</td></tr>
      <tr><td style='padding:3px 8px;'>Productos</td><td style='padding:3px 8px;'>{sale.Products}</td></tr>
      <tr><td style='padding:3px 8px;'>Pago</td><td style='padding:3px 8px;'>{sale.PaymentMethod}</td></tr>
      <tr><td style='padding:3px 8px;'>Total</td><td style='padding:3px 8px; font-weight:bold;'>$ {sale.PrecioTotal:N0}{discountInfo}</td></tr>
    </table>
  </div>
");
                }
            }

            // ---- DETALLE DE DEVOLUCIONES ----
            if (report.ReturnDetails != null && report.ReturnDetails.Count > 0)
            {
                decimal totalDevoluciones = report.ReturnDetails.Sum(r => r.TotalReturned);
                sb.Append($@"
  <div class='section-title' style='color:#d32f2f;'>🔄 Devoluciones del Día ({report.ReturnDetails.Count})</div>
  <table>
    <tr style='background:#fff3f3;'>
      <td style='font-weight:bold;'>Venta</td>
      <td style='font-weight:bold;'>Monto</td>
      <td style='font-weight:bold;'>Hora</td>
    </tr>
");
                foreach (var ret in report.ReturnDetails)
                {
                    sb.Append($@"
    <tr>
      <td>#{ret.SaleId}</td>
      <td style='color:#d32f2f; font-weight:bold;'>$ {ret.TotalReturned:N0}</td>
      <td>{ret.ReturnDate:HH:mm}</td>
    </tr>
");
                }
                sb.Append($@"
    <tr class='total-row' style='background:#d32f2f !important;'>
      <td><strong>Total Devoluciones</strong></td>
      <td colspan='2'><strong>$ {totalDevoluciones:N0}</strong></td>
    </tr>
  </table>
");
            }
            else
            {
                sb.Append(@"
  <div class='section-title' style='color:#388e3c;'>🔄 Devoluciones del Día</div>
  <table>
    <tr><td style='color:#388e3c;'>✅ Sin devoluciones registradas</td><td></td></tr>
  </table>
");
            }

            sb.Append($@"
  <div class='footer'>
    ArcangelPos • {DateTime.Now:dd/MM/yyyy HH:mm} • Reporte automático del sistema
  </div>
</div>
</body>
</html>");

            return sb.ToString();
        }
    }

    public class ReturnDetailEmailModel
    {
        public long SaleId { get; set; }
        public decimal TotalReturned { get; set; }
        public decimal Descuento { get; set; }
        public string ClientName { get; set; } = "Público General";
        public string SellerName { get; set; } = "N/A";
        public DateTime SaleDate { get; set; } = DateTime.Now;
        public List<ReturnProductItem> Products { get; set; } = new List<ReturnProductItem>();
        public List<ReturnPaymentItem> Payments { get; set; } = new List<ReturnPaymentItem>();
    }

    public class ReturnProductItem
    {
        public string ProductName { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal Precio { get; set; }
        public decimal Subtotal => Cantidad * Precio;
    }

    public class ReturnPaymentItem
    {
        public string MeanName { get; set; } = "";
        public decimal Amount { get; set; }
    }
}
