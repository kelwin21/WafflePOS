using System;
using System.Collections.Generic;

namespace ArcangelPos.Models
{
    public class PreSale
    {
        public ulong Id { get; set; }
        public ulong IdCliente { get; set; }
        public int? TableNumber { get; set; }
        public string TableDisplay => TableNumber.HasValue && TableNumber.Value > 0 ? $"Mesa {TableNumber.Value}" : "Para Llevar / Sin Mesa";
        public string FormattedTotal => decimal.TryParse(PrecioTotal, out var t) ? $"$ {t:N0}" : $"$ {PrecioTotal}";
        public string PrecioTotal { get; set; }
        public string Descuento { get; set; }
        public ulong IdPago { get; set; }
        public ulong IdUsuario { get; set; }
        public int IdStore { get; set; }
        public DateTime CreatedAt { get; set; }

        // Joined properties
        public string ClientName { get; set; }
        public string ClientDocument { get; set; }
    }

    public class PreSalesProduct
    {
        public ulong Id { get; set; }
        public ulong IdSale { get; set; }
        public ulong IdProduct { get; set; }
        public int Cantidad { get; set; }
        public decimal Precio { get; set; }
        public string ProductName { get; set; }
    }
}
