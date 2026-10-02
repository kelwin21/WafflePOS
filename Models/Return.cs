using System;

namespace ArcangelPos.Models
{
    public class Return
    {
        public int Id { get; set; }
        public int IdSale { get; set; }
        public int IdProduct { get; set; }
        public int Quantity { get; set; }
        public decimal TotalAmount { get; set; }
        public string Reason { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
