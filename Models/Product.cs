using System;

namespace ArcangelPos.Models
{
    public class Product
    {
        public ulong Id { get; set; }
        public int IdStore { get; set; }
        public string Name { get; set; }
        public int Quantity { get; set; }
        public int? QuantityOld { get; set; }
        public string PriceSale { get; set; } // En la DB es varchar, lo mantendremos así por coherencia o convertiremos a decimal si es necesario
        public string? Category { get; set; }
        public decimal CostPrice { get; set; }
        public int MinStock { get; set; } = 5;
        public int? IdClasification { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Helper para mostrar precio formateado
        public string FormattedPrice => $"$ {PriceSale}";
        public bool IsLowStock => Quantity <= MinStock;
    }
}
