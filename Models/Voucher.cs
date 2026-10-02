using System;

namespace ArcangelPos.Models
{
    public class Voucher
    {
        public int Id { get; set; }
        public int IdStore { get; set; }
        public int IdCostType { get; set; }
        public string Descripcion { get; set; }
        public string Proveedor { get; set; }
        public decimal Valor { get; set; }
        public string Status { get; set; } = "ACTIVO";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
