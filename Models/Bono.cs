using System;

namespace ArcangelPos.Models
{
    public class Bono
    {
        public int Id { get; set; }
        public string Codigo { get; set; }
        public string Tipo { get; set; } // "MONETARIO" o "PORCENTAJE"
        public decimal Valor { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public string Status { get; set; } = "ACTIVO"; // "ACTIVO", "USADO", "ANULADO"
        public ulong? IdSaleUsed { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public string ComputedStatus
        {
            get
            {
                if (Status == "ACTIVO" && FechaFin.HasValue && FechaFin.Value < DateTime.Now)
                {
                    return "VENCIDO";
                }
                return Status;
            }
        }
    }
}
