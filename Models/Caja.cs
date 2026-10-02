using System;

namespace ArcangelPos.Models
{
    public class Caja
    {
        public int Id { get; set; }
        public decimal Initial { get; set; }
        public decimal Closure { get; set; }
        public DateTime Fecha { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
