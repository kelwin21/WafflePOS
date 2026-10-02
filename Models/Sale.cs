using System;
using System.Collections.Generic;

namespace ArcangelPos.Models
{
    public class Sale
    {
        public ulong Id { get; set; }
        public int IdCliente { get; set; }
        public string PrecioTotal { get; set; }
        public string Descuento { get; set; }
        public string Observaciones { get; set; }
        public int IdPago { get; set; }
        public int IdUsuario { get; set; }
        public ulong? IdVendedor { get; set; }
        public int? IdStore { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Extra properties for display/printing
        public string ClientName { get; set; }
        public string ClientDocument { get; set; }

        public List<SaleProduct> Products { get; set; } = new List<SaleProduct>();
    }

    public class SaleProduct
    {
        public ulong Id { get; set; }
        public int IdSale { get; set; }
        public int Cantidad { get; set; }
        public ulong? IdProduct { get; set; }
        public int Precio { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Propiedad de navegación opcional
        public string ProductName { get; set; }
    }
}
