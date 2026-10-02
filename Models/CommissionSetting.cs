using System;

namespace ArcangelPos.Models
{
    public class CommissionSetting
    {
        public int Id { get; set; }
        public string Tipo { get; set; } // "POR_VENTA" o "POR_PRODUCTO"
        public int MinimoCantidad { get; set; }
        public decimal MinimoValor { get; set; }
        public decimal ValorComision { get; set; }
        public bool EsPorcentaje { get; set; }
    }
}
