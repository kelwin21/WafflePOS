using System;

namespace ArcangelPos.Models
{
    public class Vendedor
    {
        public int Id { get; set; }
        public string Nombre { get; set; }
        public bool Activo { get; set; }
        public decimal ComisionPorcentaje { get; set; } = 0;
        public decimal ComisionMonto { get; set; } = 0;
        public int TipoComision { get; set; } = 0; // 0: %, 1: Fixed
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        
        // UI helpers
        public string EstadoTexto => Activo ? "ACTIVO" : "INACTIVO";
        public string ToggleTexto => Activo ? "Desactivar" : "Activar";
    }
}
