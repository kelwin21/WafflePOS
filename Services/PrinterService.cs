using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
using ArcangelPos.Models;
using ArcangelPos.UI;
using System.Linq;
using ArcangelPos.Data;
using Dapper;

namespace ArcangelPos.Services
{
    public class PrinterService
    {
        public void PrintSaleTicket(Sale sale, IEnumerable<SaleItemViewModel> items, decimal discount, decimal total, decimal paid, decimal change, IEnumerable<PaymentAllocation> payments = null)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };
                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                WriteStoreHeader(ms, enc);

                ms.Write(center, 0, center.Length);
                ms.Write(enc.GetBytes($"FACTURA N#: {sale.Id}\n"), 0, enc.GetByteCount($"FACTURA N#: {sale.Id}\n"));
                ms.Write(enc.GetBytes($"Fecha: {sale.CreatedAt:dd/MM/yyyy HH:mm}\n\n"), 0, enc.GetByteCount($"Fecha: {sale.CreatedAt:dd/MM/yyyy HH:mm}\n\n"));

                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, "CLIENTE: " + (sale.ClientName ?? "Publico General") + "\n");
                WriteText(ms, enc, "--------------------------------\n");

                foreach (var item in items)
                {
                    // Línea 1: nombre del producto
                    string name = item.ProductName.Length > 32 ? item.ProductName.Substring(0, 32) : item.ProductName;
                    WriteText(ms, enc, name + "\n");
                    // Línea 2: cantidad x precio = subtotal
                    string detail = $"  {item.Cantidad} x {item.Precio:N0}    {item.Subtotal:N0}";
                    WriteText(ms, enc, detail + "\n");
                }

                WriteText(ms, enc, "--------------------------------\n");
                WriteText(ms, enc, $"DESCUENTO:       {discount,15:N0}\n");

                // Mostrar bono aplicado si existe
                if (payments != null)
                {
                    var bonoPayment = payments.FirstOrDefault(p => !string.IsNullOrEmpty(p.BonoCode));
                    if (bonoPayment != null)
                    {
                        string bonoDesc = bonoPayment.BonoTipo == "PORCENTAJE"
                            ? $"{bonoPayment.BonoValor:N0}% desc."
                            : $"$ {bonoPayment.Amount:N0}";
                        WriteText(ms, enc, $"BONO ({bonoPayment.BonoCode}): {bonoDesc,9}\n");
                    }
                }

                WriteText(ms, enc, $"TOTAL:           {total,15:N0}\n");
                WriteText(ms, enc, $"RECIBIDO:        {paid,15:N0}\n");
                WriteText(ms, enc, $"CAMBIO:          {change,15:N0}\n");
                
                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);

                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        public void PrintReservationTicket(Reservation res, IEnumerable<ReservedProduct> products, IEnumerable<PaymentAllocation> payments)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] boldOn = { 0x1B, 0x45, 1 };
                byte[] boldOff = { 0x1B, 0x45, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };

                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                WriteStoreHeader(ms, enc);

                ms.Write(center, 0, center.Length);
                ms.Write(boldOn, 0, boldOn.Length);
                ms.Write(enc.GetBytes("COMPROBANTE DE APARTADO\n\n"), 0, enc.GetByteCount("COMPROBANTE DE APARTADO\n\n"));
                ms.Write(boldOff, 0, boldOff.Length);
                
                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, $"FOLIO:   {res.Id}\n");
                WriteText(ms, enc, $"CLIENTE: {res.ClientName}\n");
                if (!string.IsNullOrEmpty(res.ClientDocument))
                    WriteText(ms, enc, $"DOC:     {res.ClientDocument}\n");
                if (!string.IsNullOrEmpty(res.ClientPhone))
                    WriteText(ms, enc, $"TEL:     {res.ClientPhone}\n");
                
                WriteText(ms, enc, $"FECHA:   {res.CreatedAt:dd/MM/yyyy}\n");
                if (res.DateVencimiento.HasValue)
                    WriteText(ms, enc, $"VENCE:   {res.DateVencimiento.Value:dd/MM/yyyy}\n");
                
                WriteText(ms, enc, "--------------------------------\n");
                foreach (var p in products)
                {
                    // Línea 1: nombre del producto
                    string name = p.ProductName.Length > 32 ? p.ProductName.Substring(0, 32) : p.ProductName;
                    WriteText(ms, enc, name + "\n");
                    // Línea 2: cantidad x precio = subtotal
                    string detail = $"  {p.Cantidad} x {p.Precio:N0}    {p.Subtotal:N0}";
                    WriteText(ms, enc, detail + "\n");
                }
                WriteText(ms, enc, "--------------------------------\n");
                decimal.TryParse(res.PrecioTotal, out decimal totalProductos);
                WriteText(ms, enc, $"TOTAL PRODUCTOS:   {totalProductos,13:N0}\n");
                
                if (payments != null && payments.Any())
                {
                    WriteText(ms, enc, "\nABONOS REALIZADOS:\n");
                    WriteText(ms, enc, "--------------------------------\n");
                    foreach (var pay in payments)
                    {
                        string mean = pay.MeanPaymentName.Length > 15 ? pay.MeanPaymentName.Substring(0, 15) : pay.MeanPaymentName.PadRight(15);
                        WriteText(ms, enc, $"{mean} {pay.Amount,15:N0}\n");
                    }
                    decimal totalPaid = payments.Sum(p => p.Amount);
                    WriteText(ms, enc, "--------------------------------\n");
                    ms.Write(boldOn, 0, boldOn.Length);
                    WriteText(ms, enc, $"TOTAL ABONADO:     {totalPaid,13:N0}\n");
                    
                    decimal.TryParse(res.PrecioTotal, out decimal totalRes);
                    decimal rest = totalRes - totalPaid;
                    if (rest > 0)
                        ms.Write(enc.GetBytes($"SALDO PENDIENTE:   {rest,13:N0}\n"), 0, enc.GetByteCount($"SALDO PENDIENTE:   {rest,13:N0}\n"));
                    ms.Write(boldOff, 0, boldOff.Length);
                }

                ms.Write(center, 0, center.Length);
                ms.Write(enc.GetBytes("\nRESERVA VALIDA POR 30 DIAS\n"), 0, enc.GetByteCount("\nRESERVA VALIDA POR 30 DIAS\n"));

                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);

                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        public void PrintDailyReport(DailyReportModel report)
        {

            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] doubleHeight = { 0x1B, 0x12, 0x10 };
                byte[] normalSize = { 0x1B, 0x12, 0x00 };
                byte[] cut = { 0x1D, 0x56, 41 };

                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                WriteStoreHeader(ms, enc);

                ms.Write(center, 0, center.Length);
                ms.Write(doubleHeight, 0, doubleHeight.Length);
                ms.Write(enc.GetBytes("CORTE Z\n\n"), 0, enc.GetByteCount("CORTE Z\n\n"));
                ms.Write(normalSize, 0, normalSize.Length);
                
                ms.Write(left, 0, left.Length);
                ms.Write(enc.GetBytes("Fecha de corte Z: "));
                ms.Write(doubleHeight, 0, doubleHeight.Length);
                WriteText(ms, enc, report.Date.ToString("yyyy-MM-dd") + "\n");
                ms.Write(normalSize, 0, normalSize.Length);
                WriteText(ms, enc, "--------------------------------\n");

                ms.Write(center, 0, center.Length);
                ms.Write(doubleHeight, 0, doubleHeight.Length);
                WriteText(ms, enc, "FACTURA DE VENTAS\nPROCESADAS\n");
                WriteText(ms, enc, $"DESDE: {report.VentaIdDesde}\n");
                WriteText(ms, enc, $"HASTA: {report.VentaIdHasta}\n");
                ms.Write(normalSize, 0, normalSize.Length);
                
                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, "--------------------------------\n");
                
                int transacciones = (report.VentaIdHasta > 0) ? (report.VentaIdHasta - report.VentaIdDesde + 1) : 0;
                decimal totalVouchers = report.Vouchers?.Sum(v => v.Valor) ?? 0;
                decimal subtotal = report.TotalSales + report.TotalApartados;
                decimal granTotal = (subtotal + report.MontoApertura) - totalVouchers;

                PrintReportLine(ms, enc, "TRANSACCIONES", transacciones.ToString(), false);
                PrintReportLine(ms, enc, "VENTAS CONTADO", report.TotalSales.ToString("N0"), false);
                PrintReportLine(ms, enc, "APARTADOS", report.TotalApartados.ToString("N0"), false);
                PrintReportLine(ms, enc, "SUBTOTAL", subtotal.ToString("N0"), false);
                PrintReportLine(ms, enc, "BASE DE CAJA", report.MontoApertura.ToString("N0"), false);
                PrintReportLine(ms, enc, "VALES GENERADOS", totalVouchers.ToString("N0"), false);
                
                ms.Write(enc.GetBytes("\n"), 0, 1);
                PrintReportLine(ms, enc, "GRAN TOTAL", granTotal.ToString("N0"), false);
                ms.Write(enc.GetBytes("\n"), 0, 1);

                ms.Write(left, 0, left.Length);
                ms.Write(doubleHeight, 0, doubleHeight.Length);
                ms.Write(enc.GetBytes("GENERADO POR: \n"), 0, enc.GetByteCount("GENERADO POR: \n"));
                ms.Write(normalSize, 0, normalSize.Length);
                ms.Write(enc.GetBytes(report.GeneratedBy + "\n\n"), 0, enc.GetByteCount(report.GeneratedBy + "\n\n"));

                ms.Write(center, 0, center.Length);
                ms.Write(doubleHeight, 0, doubleHeight.Length);
                WriteText(ms, enc, "DETALLES DE PAGOS\n");
                ms.Write(normalSize, 0, normalSize.Length);
                WriteText(ms, enc, "--------------------------------\n");

                foreach (var s in report.Summaries)
                {
                    decimal amount = s.Total;
                    if (s.PaymentName.ToLower().Contains("efectivo"))
                    {
                        amount -= totalVouchers;
                    }
                    
                    ms.Write(left, 0, left.Length);
                    string label = s.PaymentName.Length > 17 ? s.PaymentName.Substring(0, 17) : s.PaymentName.PadRight(17);
                    WriteText(ms, enc, label + ": ");
                    
                    string valStr = amount.ToString("N0").PadLeft(12);
                    WriteText(ms, enc, valStr + "\n");
                    
                    ms.Write(left, 0, left.Length);
                    WriteText(ms, enc, "--------------------------------\n");
                }

                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);

                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        private void PrintReportLine(MemoryStream ms, System.Text.Encoding enc, string label, string value, bool boldValue)
        {
            byte[] left = { 0x1B, 0x61, 0 };
            byte[] doubleHeight = { 0x1B, 0x21, 0x10 };
            byte[] normalSize = { 0x1B, 0x21, 0x00 };

            ms.Write(left, 0, left.Length);
            ms.Write(normalSize, 0, normalSize.Length);
            WriteText(ms, enc, label.PadRight(16) + ": ");

            if (boldValue) ms.Write(doubleHeight, 0, doubleHeight.Length);
            WriteText(ms, enc, value.PadLeft(10) + "\n");
            if (boldValue) ms.Write(normalSize, 0, normalSize.Length);
        }

        public void PrintVoucher(Voucher v)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] boldOn = { 0x1B, 0x45, 1 };
                byte[] boldOff = { 0x1B, 0x45, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };

                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                ms.Write(center, 0, center.Length);
                ms.Write(boldOn, 0, boldOn.Length);
                ms.Write(enc.GetBytes("COMPROBANTE DE VALE\n\n"), 0, enc.GetByteCount("COMPROBANTE DE VALE\n\n"));
                ms.Write(boldOff, 0, boldOff.Length);

                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, $"ID: {v.Id}\n");
                WriteText(ms, enc, $"FECHA: {v.CreatedAt:dd/MM/yyyy HH:mm}\n");
                WriteText(ms, enc, $"PROVEEDOR: {v.Proveedor}\n");
                WriteText(ms, enc, $"CONCEPTO: {v.Descripcion}\n");
                WriteText(ms, enc, "--------------------------------\n");
                ms.Write(boldOn, 0, boldOn.Length);
                WriteText(ms, enc, $"VALOR:             {v.Valor,13:N0}\n");
                ms.Write(boldOff, 0, boldOff.Length);
                WriteText(ms, enc, "--------------------------------\n");
                
                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        public void PrintBono(Bono b)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] boldOn = { 0x1B, 0x45, 1 };
                byte[] boldOff = { 0x1B, 0x45, 0 };
                byte[] bigSize = { 0x1D, 0x21, 0x11 };
                byte[] normalSize = { 0x1D, 0x21, 0x00 };
                byte[] cut = { 0x1D, 0x56, 41 };

                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                WriteStoreHeader(ms, enc);

                ms.Write(center, 0, center.Length);
                ms.Write(boldOn, 0, boldOn.Length);
                ms.Write(enc.GetBytes("BONO DE DESCUENTO\n\n"), 0, enc.GetByteCount("BONO DE DESCUENTO\n\n"));
                ms.Write(boldOff, 0, boldOff.Length);

                ms.Write(bigSize, 0, bigSize.Length);
                WriteText(ms, enc, $"{b.Codigo}\n\n");
                ms.Write(normalSize, 0, normalSize.Length);

                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, "--------------------------------\n");
                string valorStr = b.Tipo == "PORCENTAJE" ? $"{b.Valor:N0}% de Descuento" : $"$ {b.Valor:N0}";
                WriteText(ms, enc, "VALOR:     ");
                ms.Write(boldOn, 0, boldOn.Length);
                WriteText(ms, enc, valorStr + "\n");
                ms.Write(boldOff, 0, boldOff.Length);
                WriteText(ms, enc, $"ESTADO:    {b.Status}\n");
                
                if (b.FechaInicio.HasValue)
                {
                    WriteText(ms, enc, "VALIDO DESDE: ");
                    ms.Write(boldOn, 0, boldOn.Length);
                    WriteText(ms, enc, b.FechaInicio.Value.ToString("dd/MM/yyyy HH:mm") + "\n");
                    ms.Write(boldOff, 0, boldOff.Length);
                }
                if (b.FechaFin.HasValue)
                {
                    WriteText(ms, enc, "VALIDO HASTA: ");
                    ms.Write(boldOn, 0, boldOn.Length);
                    WriteText(ms, enc, b.FechaFin.Value.ToString("dd/MM/yyyy HH:mm") + "\n");
                    ms.Write(boldOff, 0, boldOff.Length);
                }
                
                WriteText(ms, enc, "--------------------------------\n");
                
                // Terminos y condiciones
                ms.Write(center, 0, center.Length);
                WriteText(ms, enc, "\n** TERMINOS Y CONDICIONES **\n");
                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, "- Uso unico e intransferible.\n");
                WriteText(ms, enc, "- Solo 1 bono por compra.\n");
                WriteText(ms, enc, "- No acumulable con otras\n");
                WriteText(ms, enc, "  promociones.\n");
                if (!b.FechaFin.HasValue)
                    WriteText(ms, enc, "- Sin fecha de vencimiento.\n");
                WriteText(ms, enc, "- No canjeable por dinero.\n");
                WriteText(ms, enc, "--------------------------------\n");

                ms.Write(center, 0, center.Length);
                WriteText(ms, enc, "Gracias por su preferencia!\n");

                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);

                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }
        public void PrintCommissionGeneral(IEnumerable<CommissionRecord> records, DateTime from, DateTime to)
        {
            var summarized = records.GroupBy(r => r.VendedorNombre)
                .Select(g => new { 
                    Nombre = g.Key, 
                    TotalVendido = g.Sum(x => x.TotalVendido), 
                    TotalComision = g.Sum(x => x.ComisionCalculada) 
                });

            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] boldOn = { 0x1B, 0x45, 1 };
                byte[] boldOff = { 0x1B, 0x45, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };
                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                ms.Write(center, 0, center.Length);
                ms.Write(boldOn, 0, boldOn.Length);
                WriteText(ms, enc, "REPORTE COMISIONES (GRAL)\n");
                WriteText(ms, enc, $"{from:dd/MM/yyyy} - {to:dd/MM/yyyy}\n\n");
                ms.Write(boldOff, 0, boldOff.Length);
                ms.Write(left, 0, left.Length);

                foreach (var row in summarized)
                {
                    string line = $"{row.Nombre,-15} {row.TotalComision,15:N0}\n";
                    WriteText(ms, enc, line);
                }
                
                WriteText(ms, enc, "--------------------------------\n");
                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);
                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        public void PrintCommissionDetailed(IEnumerable<CommissionRecord> records, DateTime from, DateTime to)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] center = { 0x1B, 0x61, 1 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] boldOn = { 0x1B, 0x45, 1 };
                byte[] boldOff = { 0x1B, 0x45, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };
                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                ms.Write(center, 0, center.Length);
                ms.Write(boldOn, 0, boldOn.Length);
                WriteText(ms, enc, "REPORTE COMISIONES (DET)\n");
                WriteText(ms, enc, $"{from:dd/MM/yyyy} - {to:dd/MM/yyyy}\n\n");
                ms.Write(boldOff, 0, boldOff.Length);
                ms.Write(left, 0, left.Length);

                foreach (var r in records.OrderBy(x => x.Fecha).ThenBy(x => x.VendedorNombre))
                {
                    string dateStr = r.Fecha.ToString("dd/MM/yy");
                    string nameStr = r.VendedorNombre.Length > 10 ? r.VendedorNombre.Substring(0, 10) : r.VendedorNombre.PadRight(10);
                    string line = $"{dateStr} {nameStr} {r.ComisionCalculada,10:N0}\n";
                    WriteText(ms, enc, line);
                }
                
                WriteText(ms, enc, "--------------------------------\n");
                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);
                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }

        private void WriteStoreHeader(MemoryStream ms, System.Text.Encoding enc)
        {
            byte[] center = { 0x1B, 0x61, 1 };
            byte[] left = { 0x1B, 0x61, 0 };
            byte[] bigSize = { 0x1D, 0x21, 0x11 }; // Double height/width
            byte[] normalSize = { 0x1D, 0x21, 0x00 };

            ms.Write(center, 0, center.Length);

            // Imprimir Logo
            // Ajuste de ancho ultra-conservador para máxima compatibilidad
            int logoWidth = 200;
            byte[] logoBytes = GetLogoBytes(logoWidth);
            if (logoBytes.Length > 0)
            {
                // Forzar alineación a la izquierda para el logo (algunas impresoras fallan si está centrado)
                ms.Write(new byte[] { 0x1B, 0x61, 0 }, 0, 3);
                // ESC 3 0 (Set line spacing to 0) to avoid gaps
                ms.Write(new byte[] { 0x1B, 0x33, 0x00 }, 0, 3);
                ms.Write(logoBytes, 0, logoBytes.Length);
                // ESC 2 (Reset line spacing)
                ms.Write(new byte[] { 0x1B, 0x32 }, 0, 2);
                WriteText(ms, enc, "\n");
            }

            // Re-centrar después del logo para que el nombre y datos de la tienda queden centrados
            ms.Write(center, 0, center.Length);
            
            var db = new DatabaseConnection();
            using (var conn = db.CreateConnection())
            {
                var store = conn.QueryFirstOrDefault<Store>("SELECT nombre, nit, direccion, telefonos FROM stores WHERE id = 1");
                if (store != null)
                {
                    ms.Write(bigSize, 0, bigSize.Length);
                    WriteText(ms, enc, store.Nombre.ToUpper() + "\n");
                    ms.Write(normalSize, 0, normalSize.Length);
                    WriteText(ms, enc, store.Nit + "\n");
                    WriteText(ms, enc, store.Direccion + "\n");
                    WriteText(ms, enc, "Telefonos: " + store.Telefonos + "\n");
                }
                else
                {
                    ms.Write(bigSize, 0, bigSize.Length);
                    WriteText(ms, enc, ConfigService.Current.BusinessName.ToUpper() + "\n");
                    ms.Write(normalSize, 0, normalSize.Length);
                }
            }
            WriteText(ms, enc, "\nRegimen Simplificado\n\n");
        }

        private void WriteText(MemoryStream ms, System.Text.Encoding enc, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            byte[] bytes = enc.GetBytes(text);
            ms.Write(bytes, 0, bytes.Length);
        }

        private void AppendFooter(MemoryStream ms, System.Text.Encoding enc)
        {
            byte[] center = { 0x1B, 0x61, 1 };
            byte[] left = { 0x1B, 0x61, 0 };
            ms.Write(center, 0, center.Length);
            WriteText(ms, enc, "\nREDES SOCIALES\n");
            WriteText(ms, enc, "--------------------------------\n");

            var db = new DatabaseConnection();
            using (var conn = db.CreateConnection())
            {
                try
                {
                    var networks = conn.Query("SELECT red, cuenta FROM social_networks ORDER BY red");
                    foreach (var n in networks)
                    {
                        ms.Write(left, 0, left.Length);
                        string line = $"{n.red,-11}: {n.cuenta,17}\n";
                        WriteText(ms, enc, line);
                        WriteText(ms, enc, "--------------------------------\n");
                    }
                }
                catch { }
            }
            // Blank lines to prevent cutting final text
            WriteText(ms, enc, "\n\n\n\n\n");
        }

        private byte[] GetLogoBytes(int targetWidth)
        {
            try
            {
                string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.jpg");
                if (!File.Exists(logoPath))
                {
                    logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.png");
                }
                
                if (!File.Exists(logoPath)) 
                {
                    LoggerService.LogInfo("Logo no encontrado en: " + AppDomain.CurrentDomain.BaseDirectory);
                    return new byte[0];
                }

                using (Bitmap bitmap = new Bitmap(logoPath))
                {
                    int height = (bitmap.Height * targetWidth) / bitmap.Width;
                    // Asegurar que el ancho sea múltiplo de 8
                    int actualWidth = ((targetWidth + 7) / 8) * 8;
                    
                    LoggerService.LogInfo($"Procesando logo: {actualWidth}x{height}");
                    
                    using (Bitmap resized = new Bitmap(bitmap, new Size(actualWidth, height)))
                    {
                        return ConvertToEscPos(resized);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error cargando logo", ex);
                return new byte[0];
            }
        }

        private byte[] ConvertToEscPos(Bitmap bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            int bytesWidth = width / 8;

            using (MemoryStream ms = new MemoryStream())
            {
                // GS v 0 m xL xH yL yH
                byte[] header = { 0x1D, 0x76, 0x30, 0x00, (byte)(bytesWidth % 256), (byte)(bytesWidth / 256), (byte)(height % 256), (byte)(height / 256) };
                ms.Write(header, 0, header.Length);

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < bytesWidth; x++)
                    {
                        byte b = 0;
                        for (int bit = 0; bit < 8; bit++)
                        {
                            int px = x * 8 + bit;
                            if (px < width)
                            {
                                Color color = bitmap.GetPixel(px, y);
                                // Umbral de luminancia para blanco/negro (standard ITU-R BT.601)
                                double luminance = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B);
                                if (luminance < 128)
                                    b |= (byte)(1 << (7 - bit));
                            }
                        }
                        ms.WriteByte(b);
                    }
                }
                return ms.ToArray();
            }
        }


        public void PrintStockReport(IEnumerable<Product> products)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] init = { 0x1B, 0x40 };
                byte[] left = { 0x1B, 0x61, 0 };
                byte[] cut = { 0x1D, 0x56, 41 };
                var enc = System.Text.Encoding.ASCII;

                ms.Write(init, 0, init.Length);
                WriteStoreHeader(ms, enc);

                WriteText(ms, enc, "REPORTE DE INVENTARIO\n");
                WriteText(ms, enc, $"Fecha: {DateTime.Now:dd/MM/yyyy HH:mm}\n\n");

                ms.Write(left, 0, left.Length);
                WriteText(ms, enc, "--------------------------------\n");
                WriteText(ms, enc, "PRODUCTO              CANTIDAD  \n");
                WriteText(ms, enc, "--------------------------------\n");

                foreach (var p in products)
                {
                    string name = p.Name.Length > 20 ? p.Name.Substring(0, 20) : p.Name.PadRight(20);
                    string line = $"{name} {p.Quantity,10:N0}\n";
                    WriteText(ms, enc, line);
                }

                WriteText(ms, enc, "--------------------------------\n");
                AppendFooter(ms, enc);
                ms.Write(cut, 0, cut.Length);

                RawPrinterHelper.SendBytesToPrinter(ConfigService.Current.PrinterName, ms.ToArray());
            }
        }
    }

    // Wrapper para enviar bytes directamente a la cola de impresión de Windows
    public static class RawPrinterHelper
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        public class DOCINFOA
        {
            [MarshalAs(UnmanagedType.LPStr)] public string pDocName;
            [MarshalAs(UnmanagedType.LPStr)] public string pOutputFile;
            [MarshalAs(UnmanagedType.LPStr)] public string pDataType;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PRINTER_DEFAULTS
        {
            public IntPtr pDataType;
            public IntPtr pDevMode;
            public int DesiredAccess;
        }

        private const int PRINTER_ACCESS_ADMINISTER = 0x4;
        private const int PRINTER_CONTROL_PURGE = 3;

        [DllImport("winspool.Drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool OpenPrinter([MarshalAs(UnmanagedType.LPStr)] string szPrinter, out IntPtr hPrinter, ref PRINTER_DEFAULTS pd);

        [DllImport("winspool.Drv", EntryPoint = "OpenPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool OpenPrinter2([MarshalAs(UnmanagedType.LPStr)] string szPrinter, out IntPtr hPrinter, IntPtr pd);

        [DllImport("winspool.Drv", EntryPoint = "ClosePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool ClosePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "SetPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool SetPrinter(IntPtr hPrinter, int Level, IntPtr pPrinter, int Command);

        public static void ClearPrintQueue(string szPrinterName)
        {
            try {
                IntPtr hPrinter = new IntPtr(0);
                PRINTER_DEFAULTS defaults = new PRINTER_DEFAULTS { DesiredAccess = PRINTER_ACCESS_ADMINISTER };
                
                if (OpenPrinter(szPrinterName, out hPrinter, ref defaults))
                {
                    SetPrinter(hPrinter, 0, IntPtr.Zero, PRINTER_CONTROL_PURGE);
                    ClosePrinter(hPrinter);
                }
            } catch { }
        }

        [DllImport("winspool.Drv", EntryPoint = "StartDocPrinterA", SetLastError = true, CharSet = CharSet.Ansi, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool StartDocPrinter(IntPtr hPrinter, int level, [In, MarshalAs(UnmanagedType.LPStruct)] DOCINFOA di);

        [DllImport("winspool.Drv", EntryPoint = "EndDocPrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool EndDocPrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "StartPagePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool StartPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "EndPagePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool EndPagePrinter(IntPtr hPrinter);

        [DllImport("winspool.Drv", EntryPoint = "WritePrinter", SetLastError = true, ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        public static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

        public static bool SendBytesToPrinter(string szPrinterName, byte[] pBytes)
        {
            // Limpiar cola de impresión antes de cada impresión para garantizar que no haya trabajos pendientes
            ClearPrintQueue(szPrinterName);
            System.Threading.Thread.Sleep(200); // Esperar a que el spooler termine de limpiar

            IntPtr hPrinter = new IntPtr(0);
            DOCINFOA di = new DOCINFOA();
            bool bSuccess = false;

            try
            {
                di.pDocName = "POS Ticket";
                di.pDataType = "RAW";

                if (OpenPrinter2(szPrinterName, out hPrinter, IntPtr.Zero))
                {
                    if (StartDocPrinter(hPrinter, 1, di))
                    {
                        if (StartPagePrinter(hPrinter))
                        {
                            int offset = 0;
                            int totalBytes = pBytes.Length;
                            int chunkSize = 1024;
                            IntPtr pUnmanagedBytes = Marshal.AllocCoTaskMem(chunkSize);
                            
                            try {
                                while (offset < totalBytes)
                                {
                                    int currentChunk = Math.Min(chunkSize, totalBytes - offset);
                                    Marshal.Copy(pBytes, offset, pUnmanagedBytes, currentChunk);
                                    bSuccess = WritePrinter(hPrinter, pUnmanagedBytes, currentChunk, out int dwWritten);
                                    if (!bSuccess) break;
                                    offset += currentChunk;
                                    // Aumentar pausa para impresoras lentas
                                    System.Threading.Thread.Sleep(50); 
                                }
                            } finally {
                                Marshal.FreeCoTaskMem(pUnmanagedBytes);
                            }
                            
                            EndPagePrinter(hPrinter);
                        }
                        EndDocPrinter(hPrinter);
                    }
                    ClosePrinter(hPrinter);
                }
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al enviar bytes a impresora", ex);
            }
            return bSuccess;
        }
    }
}
