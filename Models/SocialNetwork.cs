using System;

namespace ArcangelPos.Models
{
    public class SocialNetwork
    {
        public ulong Id { get; set; }
        public string Red { get; set; }
        public string Cuenta { get; set; }
        public int Precio { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
