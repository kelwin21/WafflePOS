using System;

namespace ArcangelPos.Models
{
    public class CommissionRecord
    {
        public int VendedorId { get; set; }
        public string VendedorNombre { get; set; }
        public decimal TotalVendido { get; set; }
        public int CantidadVentas { get; set; }
        public string ReglaAplicada { get; set; }
        public decimal ComisionCalculada { get; set; }
        public DateTime Fecha { get; set; }
    }
}
